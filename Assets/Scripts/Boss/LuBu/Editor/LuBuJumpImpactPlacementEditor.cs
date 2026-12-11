#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class LuBuJumpImpactPlacementEditor : EditorWindow
{
    bool ownsPreview;
    [MenuItem("Tools/Lu Bu/Adjust Jump Landing FX")]
    public static void Open()
    {
        var actor=LuBuAnimationTools.SelectActor();
        var window=GetWindow<LuBuJumpImpactPlacementEditor>(true,"Lu Bu - Jump Landing FX",true);
        window.position=new Rect(580,100,475,165);window.Show();window.Preview(actor);
    }
    [MenuItem("Tools/Lu Bu/Edit Jump Landing Area")]
    public static void OpenArea()
    {
        Open();
        var stage=PrefabStageUtility.GetCurrentPrefabStage();
        var area=stage.prefabContentsRoot.GetComponent<LuBuAttackDamage>().jumpLandingArea;
        if(area!=null)Selection.activeGameObject=area.gameObject;
        if(SceneView.lastActiveSceneView!=null)SceneView.lastActiveSceneView.drawGizmos=true;
        Tools.current=Tool.Move;
    }
    void Preview(GameObject actor)
    {
        EndPreview();
        var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/Boss/LuBu/LuBu_JumpLand.anim");
        AnimationMode.StartAnimationMode();ownsPreview=true;
        AnimationMode.BeginSampling();AnimationMode.SampleAnimationClip(actor,clip,.1f);AnimationMode.EndSampling();
        var placement=actor.transform.Find("JumpImpactPlacement");if(placement!=null)Selection.activeGameObject=placement.gameObject;
        Tools.current=Tool.Move;
        var scene=SceneView.lastActiveSceneView;
        if(scene!=null){scene.Show();scene.drawGizmos=false;scene.in2DMode=true;scene.Frame(new Bounds(actor.transform.position+new Vector3(0,.35f,0),new Vector3(2.1f,1.5f,.1f)),false);scene.Focus();}
        SceneView.RepaintAll();
    }
    void EndPreview(){if(ownsPreview&&AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();ownsPreview=false;}
    void OnDisable(){EndPreview();}
    void OnGUI()
    {
        EditorGUILayout.LabelField("Jump Landing Impact",EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Move JumpImpactPlacement or edit Transform. Scale X changes width; Scale Y changes flattening. Select JumpLandingArea and use Edit Collider to move its vertices.",MessageType.Info);
        if(GUILayout.Button("Save Placement and Finish",GUILayout.Height(28)))
        {
            EndPreview();var stage=PrefabStageUtility.GetCurrentPrefabStage();
            if(stage!=null){EditorSceneManager.MarkSceneDirty(stage.scene);EditorApplication.ExecuteMenuItem("File/Save");}Close();
        }
    }
}
#endif
