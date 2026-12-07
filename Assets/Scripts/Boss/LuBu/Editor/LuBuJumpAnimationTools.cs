#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class LuBuJumpAnimationTools
{
    [MenuItem("Tools/Lu Bu/Open Jump Anticipation")]
    public static void OpenAnticipation(){Open("LuBu_JumpAnticipation");}
    [MenuItem("Tools/Lu Bu/Open Jump Rise")]
    public static void OpenRise(){Open("LuBu_JumpRise");}
    [MenuItem("Tools/Lu Bu/Open Jump Fall")]
    public static void OpenFall(){Open("LuBu_JumpFall");}
    [MenuItem("Tools/Lu Bu/Open Jump Land")]
    public static void OpenLand(){Open("LuBu_JumpLand");}
    static void Open(string name)
    {
        var actor=LuBuAnimationTools.SelectActor();
        var scene=SceneView.lastActiveSceneView;
        if(scene!=null){scene.Show();scene.drawGizmos=false;scene.in2DMode=true;scene.Frame(new Bounds(actor.transform.position+new Vector3(0,.45f,0),new Vector3(1.6f,1.5f,.1f)),false);}
        var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/Boss/LuBu/"+name+".anim");
        var window=EditorWindow.GetWindow<AnimationWindow>();window.position=new Rect(320,930,1680,430);window.Show();window.animationClip=clip;
        EditorApplication.delayCall+=()=>{if(actor==null||window==null)return;Selection.activeGameObject=actor;window.animationClip=clip;window.previewing=true;window.time=0;window.Repaint();SceneView.RepaintAll();};
    }
}
#endif

