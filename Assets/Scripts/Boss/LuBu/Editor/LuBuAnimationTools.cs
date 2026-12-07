#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LuBuAnimationTools
{
    public static GameObject SelectActor()
    {
        foreach(var window in Resources.FindObjectsOfTypeAll<LuBuSlashPositionEditor>())window.Close();
        foreach(var window in Resources.FindObjectsOfTypeAll<LuBuThirdAttackPreview>())window.Close();
        foreach(var window in Resources.FindObjectsOfTypeAll<LuBuJumpImpactPlacementEditor>())window.Close();
        foreach(var window in Resources.FindObjectsOfTypeAll<AnimationWindow>()){window.playing=false;window.previewing=false;}
        if(AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();
        var stage=PrefabStageUtility.GetCurrentPrefabStage();
        if(stage==null||stage.assetPath!="Assets/Prefabs/Boss/LuBu/LuBu.prefab")stage=PrefabStageUtility.OpenPrefab("Assets/Prefabs/Boss/LuBu/LuBu.prefab");
        Selection.activeGameObject=stage.prefabContentsRoot;return stage.prefabContentsRoot;
    }
    [MenuItem("Tools/Lu Bu/Open Third Animation")]
    public static void OpenThird()
    {
        var actor=SelectActor();var clip=actor.GetComponent<LuBuThirdAttackFX>().thirdClip;
        var scene=SceneView.lastActiveSceneView;
        if(scene!=null){scene.Show();scene.drawGizmos=false;scene.in2DMode=true;scene.Frame(new Bounds(actor.transform.position+new Vector3(.35f,.5f,0),new Vector3(2.4f,1.8f,.1f)),false);}
        var window=EditorWindow.GetWindow<AnimationWindow>();window.titleContent=new GUIContent("Animation");
        window.position=new Rect(320,930,1680,430);window.Show();window.playing=false;window.previewing=false;window.animationClip=clip;
        EditorApplication.delayCall+=()=>{if(window==null||actor==null)return;Selection.activeGameObject=actor;window.animationClip=clip;window.previewing=true;window.time=LuBuThirdAttackFX.ImpactTime;window.Repaint();SceneView.RepaintAll();};
    }
    [MenuItem("Tools/Lu Bu/Open Animator")]
    public static void OpenAnimator()
    {
        var actor=SelectActor();AssetDatabase.OpenAsset(actor.GetComponent<Animator>().runtimeAnimatorController);
    }
}

[CustomEditor(typeof(LuBuThirdAttackFX))]
public sealed class LuBuThirdAttackInspector : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.LabelField("Lu Bu Animation Tools",EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if(GUILayout.Button("Open Third Animation"))LuBuAnimationTools.OpenThird();
        if(GUILayout.Button("Open Animator"))LuBuAnimationTools.OpenAnimator();
        EditorGUILayout.EndHorizontal();
        if(GUILayout.Button("Preview Full Combo + Particles"))LuBuThirdAttackPreview.Open();
        EditorGUILayout.HelpBox("Animator shows state transitions. Animation previews the authored visual tracks. Use the full-combo preview for procedural summon / dissolve particles.",MessageType.Info);
        DrawDefaultInspector();
        if(GUILayout.Button("Rebuild Native Visual Tracks"))LuBuNativeAnimationBaker.BakeAll();
    }
}
#endif


