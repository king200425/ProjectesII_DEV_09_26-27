#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Records existing visual logic into native clips without animating placement or damage shapes.</summary>
public static class LuBuNativeAnimationBaker
{
    const string PrefabPath="Assets/Prefabs/Boss/LuBu/LuBu.prefab";
    sealed class Tracks
    {
        public readonly Dictionary<EditorCurveBinding,List<Keyframe>> floats=new();
        public readonly Dictionary<EditorCurveBinding,List<ObjectReferenceKeyframe>> objects=new();
        readonly Transform root;
        public Tracks(Transform root){this.root=root;}
        string Path(Transform target)=>AnimationUtility.CalculateTransformPath(target,root);
        public void Float(Component target,string property,float time,float value)
        {
            var binding=EditorCurveBinding.FloatCurve(Path(target.transform),target.GetType(),property);
            if(!floats.TryGetValue(binding,out var keys))floats.Add(binding,keys=new List<Keyframe>());
            if(keys.Count==0||!Mathf.Approximately(keys[^1].value,value))keys.Add(new Keyframe(time,value));
        }
        public void Sprite(SpriteRenderer renderer,float time)
        {
            if(renderer==null)return;
            var binding=EditorCurveBinding.PPtrCurve(Path(renderer.transform),typeof(SpriteRenderer),"m_Sprite");
            if(!objects.TryGetValue(binding,out var keys))objects.Add(binding,keys=new List<ObjectReferenceKeyframe>());
            if(keys.Count==0||keys[^1].value!=renderer.sprite)keys.Add(new ObjectReferenceKeyframe{time=time,value=renderer.sprite});
        }
        public void Renderer(SpriteRenderer renderer,float time,bool sprite=false)
        {
            if(renderer==null)return;
            Float(renderer,"m_Enabled",time,renderer.enabled?1:0);
            Float(renderer,"m_Color.r",time,renderer.color.r);Float(renderer,"m_Color.g",time,renderer.color.g);
            Float(renderer,"m_Color.b",time,renderer.color.b);Float(renderer,"m_Color.a",time,renderer.color.a);
            if(sprite)Sprite(renderer,time);
        }
        public void Position(Transform target,float time)
        {
            Float(target,"m_LocalPosition.x",time,target.localPosition.x);Float(target,"m_LocalPosition.y",time,target.localPosition.y);Float(target,"m_LocalPosition.z",time,target.localPosition.z);
        }
        public void Weapon(Transform target,float time)
        {
            Position(target,time);Float(target,"localEulerAnglesRaw.z",time,Mathf.DeltaAngle(0,target.localEulerAngles.z));
            Float(target,"m_LocalScale.x",time,target.localScale.x);Float(target,"m_LocalScale.y",time,target.localScale.y);Float(target,"m_LocalScale.z",time,target.localScale.z);
        }
        public void Write(AnimationClip clip)
        {
            var bindings=new List<EditorCurveBinding>();var curves=new List<AnimationCurve>();
            foreach(var pair in floats)
            {
                var curve=new AnimationCurve(pair.Value.ToArray());
                for(int i=0;i<curve.length;i++){AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.Constant);AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.Constant);}
                bindings.Add(pair.Key);curves.Add(curve);
            }
            AnimationUtility.SetEditorCurves(clip,bindings.ToArray(),curves.ToArray());
            foreach(var pair in objects)AnimationUtility.SetObjectReferenceCurve(clip,pair.Key,pair.Value.ToArray());
        }
    }
    [MenuItem("Tools/Lu Bu/Rebuild Native Visual Tracks")]
    public static void BakeAll()
    {
        foreach(var window in Resources.FindObjectsOfTypeAll<LuBuSlashPositionEditor>())window.Close();
        foreach(var window in Resources.FindObjectsOfTypeAll<LuBuThirdAttackPreview>())window.Close();
        if(AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        GameObject actor=UnityEngine.Object.Instantiate(prefab);actor.hideFlags=HideFlags.HideAndDontSave;
        try
        {
            actor.GetComponent<Animator>().enabled=false;
            var fx=actor.GetComponent<LuBuThirdAttackFX>();var flash=actor.GetComponent<LuBuBladeFlash>();var ground=actor.GetComponent<LuBuGroundImpactFX>();
            var clip=fx.thirdClip;var events=AnimationUtility.GetAnimationEvents(clip);var settings=AnimationUtility.GetAnimationClipSettings(clip);
            var tracks=new Tracks(actor.transform);var times=new SortedSet<float>();
            for(int i=0;i<=112;i++)times.Add(i/48f);
            foreach(float t in new[]{LuBuThirdAttackFX.SummonStart,LuBuThirdAttackFX.SummonEnd,LuBuThirdAttackFX.ImpactTime,LuBuThirdAttackFX.RecoveryStart,LuBuThirdAttackFX.DissolveStart,LuBuThirdAttackFX.GoneTime,LuBuThirdAttackFX.Duration})times.Add(t);
            fx.ResetEffect();flash.Hide();ground.Hide();
            foreach(float time in times)
            {
                clip.SampleAnimation(actor,time);fx.Evaluate(time,0);flash.Sample(3,time-LuBuThirdAttackFX.ImpactTime);ground.Sample(time-LuBuThirdAttackFX.ImpactTime);
                tracks.Weapon(fx.weaponRenderer.transform,time);tracks.Renderer(fx.weaponRenderer,time);
                var block=new MaterialPropertyBlock();fx.weaponRenderer.GetPropertyBlock(block);tracks.Float(fx.weaponRenderer,"material._Reveal",time,block.GetFloat("_Reveal"));
                tracks.Position(fx.plumeRenderer.transform,time);tracks.Renderer(fx.plumeRenderer,time,true);
                tracks.Renderer(flash.firstSlash,time);tracks.Renderer(flash.secondSlash,time);tracks.Renderer(flash.thirdSlash,time);
                tracks.Renderer(ground.flame,time,true);tracks.Renderer(ground.burst,time,true);
            }
            tracks.Write(clip);AnimationUtility.SetAnimationClipSettings(clip,settings);AnimationUtility.SetAnimationEvents(clip,events);EditorUtility.SetDirty(clip);

            var first=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/Boss/LuBu/LuBu_Attack.anim");
            var firstEvents=AnimationUtility.GetAnimationEvents(first);var firstSettings=AnimationUtility.GetAnimationClipSettings(first);var firstTracks=new Tracks(actor.transform);
            fx.ResetEffect();ground.Hide();
            var firstTimes=new SortedSet<float>();for(int i=0;i<=Mathf.FloorToInt((first.length-.0001f)*48);i++)firstTimes.Add(Mathf.Min(i/48f,first.length));
            firstTimes.Add(4f/12);firstTimes.Add(7f/12);firstTimes.Add(4f/12+flash.duration);firstTimes.Add(7f/12+flash.duration);
            foreach(float time in firstTimes)
            {
                first.SampleAnimation(actor,time);fx.Evaluate(-1,0);ground.Hide();flash.Sample(time>=7f/12?2:1,time-(time>=7f/12?7f/12:4f/12));
                firstTracks.Renderer(flash.firstSlash,time);firstTracks.Renderer(flash.secondSlash,time);firstTracks.Renderer(flash.thirdSlash,time);
                firstTracks.Renderer(fx.weaponRenderer,time);firstTracks.Renderer(fx.plumeRenderer,time);
                firstTracks.Renderer(ground.flame,time);firstTracks.Renderer(ground.burst,time);
            }
            firstTracks.Write(first);AnimationUtility.SetAnimationClipSettings(first,firstSettings);AnimationUtility.SetAnimationEvents(first,firstEvents);EditorUtility.SetDirty(first);
            AssetDatabase.SaveAssets();
        }
        finally{UnityEngine.Object.DestroyImmediate(actor);}
    }
}
#endif

