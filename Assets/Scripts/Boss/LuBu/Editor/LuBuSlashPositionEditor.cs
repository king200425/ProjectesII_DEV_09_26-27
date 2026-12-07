#if UNITY_EDITOR
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Temporarily samples the hit pose; only the child transforms are edited and saved.</summary>
public sealed class LuBuSlashPositionEditor : EditorWindow
{
    const string PrefabPath="Assets/Prefabs/Boss/LuBu/LuBu.prefab";
    bool ownsPreview;
    int strike=1;
    bool editingGround;

    [MenuItem("Tools/Lu Bu/Adjust Slash Positions")]
    public static void Open()
    {
        foreach(var old in Resources.FindObjectsOfTypeAll<LuBuThirdAttackPreview>())old.Close();
        foreach(var jumpTool in Resources.FindObjectsOfTypeAll<LuBuJumpImpactPlacementEditor>())jumpTool.Close();
        foreach(var old in Resources.FindObjectsOfTypeAll<AnimationWindow>())old.Close();
        foreach(var old in Resources.FindObjectsOfTypeAll<EditorWindow>())if(old.GetType().Name=="GameView")old.Close();
        var window=GetWindow<LuBuSlashPositionEditor>(true,"Lu Bu - Slash Placement",true);
        window.position=new Rect(580,100,475,290);window.Show();window.Edit(1);
    }
    [MenuItem("Tools/Lu Bu/Edit First Hit Area")]
    public static void OpenHitArea()
    {
        Open();GetWindow<LuBuSlashPositionEditor>().SelectFirstHitArea();
    }
    [MenuItem("Tools/Lu Bu/Adjust Third Slash Position")]
    public static void OpenThird()
    {
        Open();GetWindow<LuBuSlashPositionEditor>().Edit(3);
    }
    [MenuItem("Tools/Lu Bu/Adjust Ground Impact")]
    public static void OpenGround()
    {
        Open();GetWindow<LuBuSlashPositionEditor>().EditGround();
    }
    [MenuItem("Tools/Lu Bu/Edit Ground Impact Area")]
    public static void OpenGroundArea()
    {
        Open();GetWindow<LuBuSlashPositionEditor>().SelectGroundArea();
    }
    void SelectGroundArea()
    {
        EditGround();
        var root=PrefabStageUtility.GetCurrentPrefabStage().prefabContentsRoot;
        var area=root.GetComponent<LuBuAttackDamage>().groundImpactArea;
        if(area!=null)Selection.activeGameObject=area.gameObject;
        Tools.current=Tool.Move;SceneView.RepaintAll();
    }
    void TrackSprite(SpriteRenderer renderer)
    {
        SetVisible(renderer,true);
        var root=PrefabStageUtility.GetCurrentPrefabStage().prefabContentsRoot;
        string path=AnimationUtility.CalculateTransformPath(renderer.transform,root.transform);
        AddPreviewProperty(EditorCurveBinding.PPtrCurve(path,typeof(SpriteRenderer),"m_Sprite"),
            new PropertyModification{target=renderer,propertyPath="m_Sprite",objectReference=renderer.sprite},true);
    }
    void EditGround()
    {
        Edit(3);
        var root=PrefabStageUtility.GetCurrentPrefabStage().prefabContentsRoot;
        var ground=root.GetComponent<LuBuGroundImpactFX>();if(ground==null)return;
        TrackTransform(ground.facingRoot);TrackSprite(ground.flame);TrackSprite(ground.burst);
        ground.Sample(.2f);editingGround=true;
        Selection.activeGameObject=ground.placement.gameObject;Tools.current=Tool.Move;
        var scene=SceneView.lastActiveSceneView;
        if(scene!=null){scene.Frame(new Bounds(root.transform.position+new Vector3(.5f,.45f,0),new Vector3(2.6f,1.8f,.1f)),false);scene.Focus();}
        Repaint();SceneView.RepaintAll();
    }
    void SelectFirstHitArea()
    {
        Edit(1);
        var root=PrefabStageUtility.GetCurrentPrefabStage().prefabContentsRoot;
        Selection.activeGameObject=root.GetComponent<LuBuAttackDamage>().hitArea.gameObject;
        Tools.current=Tool.Move;
        SceneView.RepaintAll();
    }
    void OnEnable(){EditorApplication.playModeStateChanged+=PlayModeChanged;}
    void OnDisable(){EndPreview();EditorApplication.playModeStateChanged-=PlayModeChanged;}
    void PlayModeChanged(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingEditMode)EndPreview();}
    void EndPreview()
    {
        if(ownsPreview&&AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();
        ownsPreview=false;
    }
    static void AddPreviewProperty(EditorCurveBinding binding,PropertyModification modification,bool keepOverride)
    {
        if(!AnimationMode.IsPropertyAnimated(modification.target,modification.propertyPath))
            AnimationMode.AddPropertyModification(binding,modification,keepOverride);
    }
    void Track(SpriteRenderer renderer,string property,string original)
    {
        var root=PrefabStageUtility.GetCurrentPrefabStage().prefabContentsRoot;
        var binding=EditorCurveBinding.FloatCurve(AnimationUtility.CalculateTransformPath(renderer.transform,root.transform),typeof(SpriteRenderer),property);
        AddPreviewProperty(binding,new PropertyModification{target=renderer,propertyPath=property,value=original},true);
    }
    void SetVisible(SpriteRenderer renderer,bool visible)
    {
        if(renderer==null)return;
        Track(renderer,"m_Enabled",renderer.enabled?"1":"0");
        var color=renderer.color;
        Track(renderer,"m_Color.r",color.r.ToString(CultureInfo.InvariantCulture));
        Track(renderer,"m_Color.g",color.g.ToString(CultureInfo.InvariantCulture));
        Track(renderer,"m_Color.b",color.b.ToString(CultureInfo.InvariantCulture));
        Track(renderer,"m_Color.a",color.a.ToString(CultureInfo.InvariantCulture));
        renderer.enabled=visible;renderer.color=Color.white;
    }
    void TrackTransform(Transform target)
    {
        var root=PrefabStageUtility.GetCurrentPrefabStage().prefabContentsRoot;
        var serialized=new SerializedObject(target);
        string path=AnimationUtility.CalculateTransformPath(target,root.transform);
        foreach(string property in new[]{"m_LocalPosition.x","m_LocalPosition.y","m_LocalPosition.z",
            "m_LocalRotation.x","m_LocalRotation.y","m_LocalRotation.z","m_LocalRotation.w",
            "m_LocalScale.x","m_LocalScale.y","m_LocalScale.z"})
        {
            AddPreviewProperty(EditorCurveBinding.FloatCurve(path,typeof(Transform),property),
                new PropertyModification{target=target,propertyPath=property,value=serialized.FindProperty(property).floatValue.ToString(CultureInfo.InvariantCulture)},true);
        }
    }
    void SampleThirdPose(LuBuThirdAttackFX fx)
    {
        TrackTransform(fx.weaponRenderer.transform);TrackTransform(fx.weaponRenderer.transform.parent);
        TrackTransform(fx.plumeRenderer.transform);
        Track(fx.weaponRenderer,"m_Enabled",fx.weaponRenderer.enabled?"1":"0");
        Track(fx.plumeRenderer,"m_Enabled",fx.plumeRenderer.enabled?"1":"0");
        Track(fx.plumeRenderer,"m_FlipX",fx.plumeRenderer.flipX?"1":"0");
        var root=PrefabStageUtility.GetCurrentPrefabStage().prefabContentsRoot;
        string path=AnimationUtility.CalculateTransformPath(fx.plumeRenderer.transform,root.transform);
        AddPreviewProperty(EditorCurveBinding.PPtrCurve(path,typeof(SpriteRenderer),"m_Sprite"),
            new PropertyModification{target=fx.plumeRenderer,propertyPath="m_Sprite",objectReference=fx.plumeRenderer.sprite},true);
        fx.Evaluate(LuBuThirdAttackFX.ImpactTime+.02f,0);
    }
    void Edit(int next)
    {
        if(EditorApplication.isPlaying)return;
        editingGround=false;
        EndPreview();
        if(AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();
        var stage=PrefabStageUtility.GetCurrentPrefabStage();
        if(stage==null||stage.assetPath!=PrefabPath)stage=PrefabStageUtility.OpenPrefab(PrefabPath);
        var root=stage.prefabContentsRoot;var flash=root.GetComponent<LuBuBladeFlash>();
        if(flash==null||flash.firstSlash==null||flash.secondSlash==null)return;
        var fx=root.GetComponent<LuBuThirdAttackFX>();
        if(next==3&&flash.thirdSlash==null)return;
        var clip=next==3?fx.thirdClip:AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/Boss/LuBu/LuBu_Attack.anim");
        float time=next==3?LuBuThirdAttackFX.ImpactTime+.02f:(next==1?4f:7f)/12f+.001f;
        AnimationMode.StartAnimationMode();ownsPreview=true;
        AnimationMode.BeginSampling();AnimationMode.SampleAnimationClip(root,clip,time);AnimationMode.EndSampling();
        SetVisible(flash.firstSlash,next==1);SetVisible(flash.secondSlash,next==2);
        SetVisible(flash.thirdSlash,next==3);
        if(next==3)SampleThirdPose(fx);
        strike=next;
        Selection.activeGameObject=(next==1?flash.firstSlash:next==2?flash.secondSlash:flash.thirdSlash).gameObject;
        Tools.current=Tool.Move;
        var scene=SceneView.lastActiveSceneView;
        if(scene!=null){scene.drawGizmos=true;scene.in2DMode=true;scene.Frame(new Bounds(root.transform.position+new Vector3(next==3?.4f:.1f,.5f,0),next==3?new Vector3(2.4f,1.8f,.1f):new Vector3(1.7f,1.5f,.1f)),false);scene.Focus();}
        SceneView.RepaintAll();Repaint();
    }
    void Finish()
    {
        EndPreview();
        var stage=PrefabStageUtility.GetCurrentPrefabStage();
        if(stage!=null&&stage.assetPath==PrefabPath){EditorSceneManager.MarkSceneDirty(stage.scene);EditorApplication.ExecuteMenuItem("File/Save");}
        Close();
    }
    void OnGUI()
    {
        EditorGUILayout.LabelField(editingGround?"Editing: Ground Impact FX":"Editing: Strike "+strike+" Slash",EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(editingGround?"Move or scale GroundImpactPlacement for both layers. Edit GroundFlame / GroundBurst children to adjust each layer. W: Move, E: Rotate, R: Scale.":"Drag the selected slash in Scene or edit its Transform in Inspector. W: Move, E: Rotate, R: Scale. Strike 2 uses Flip Y.",MessageType.Info);
        EditorGUILayout.BeginHorizontal();
        if(GUILayout.Button("Edit Strike 1 (Frame 4)"))Edit(1);
        if(GUILayout.Button("Edit Strike 2 (Frame 7)"))Edit(2);
        if(GUILayout.Button("Edit Strike 3 (Slam)"))Edit(3);
        EditorGUILayout.EndHorizontal();
        if(GUILayout.Button("Edit Strike 1 Hit Area"))SelectFirstHitArea();
        if(GUILayout.Button("Edit Ground Impact FX"))EditGround();
        if(GUILayout.Button("Edit Ground Impact Area"))SelectGroundArea();
        if(GUILayout.Button("Save Placement and Finish",GUILayout.Height(28)))Finish();
        EditorGUILayout.LabelField("Slash transforms are saved; temporary preview poses are restored.",EditorStyles.miniLabel);
    }
}
#endif







