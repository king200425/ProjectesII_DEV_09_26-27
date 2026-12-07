#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public sealed class LuBuThirdAttackPreview : EditorWindow
{
    PreviewRenderUtility preview;
    GameObject actor;
    LuBuThirdAttackFX effect;
    LuBuBladeFlash bladeFlash;
    LuBuGroundImpactFX groundImpact;
    AnimationClip firstClip;
    float firstHitTime=4f/12f,secondHitTime=7f/12f;
    Material bodyMaterial;
    float clock;
    double previousUpdate;
    bool playing=true, wholeCombo=true;
    float Total => LuBuThirdAttackFX.Duration+(wholeCombo&&firstClip!=null?firstClip.length:0);

    [MenuItem("Tools/Lu Bu/Preview Third Attack")]
    public static void Open()
    {
        var window=GetWindow<LuBuThirdAttackPreview>(true,"Lu Bu - Attack Preview",true);
        window.minSize=new Vector2(700,560);
        window.position=new Rect(440,180,850,680);
        window.Show();
    }
    void OnEnable() { EditorApplication.update+=Tick; previousUpdate=EditorApplication.timeSinceStartup; }
    void OnDisable()
    {
        EditorApplication.update-=Tick;
        if(preview!=null) preview.Cleanup();
        preview=null;
        if(bodyMaterial!=null) DestroyImmediate(bodyMaterial);
    }
    void Initialize()
    {
        if(preview!=null) return;
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Boss/LuBu/LuBu.prefab");
        if(asset==null || asset.GetComponent<LuBuThirdAttackFX>()==null) return;
        preview=new PreviewRenderUtility();
        actor=Instantiate(asset);actor.hideFlags=HideFlags.HideAndDontSave;
        preview.AddSingleGO(actor);
        actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        actor.transform.localScale=Vector3.one;
        effect=actor.GetComponent<LuBuThirdAttackFX>();
        bladeFlash=actor.GetComponent<LuBuBladeFlash>();
        groundImpact=actor.GetComponent<LuBuGroundImpactFX>();
        actor.GetComponent<Animator>().enabled=false;
        firstClip=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/Boss/LuBu/LuBu_Attack.anim");
        if(firstClip!=null)foreach(var evt in AnimationUtility.GetAnimationEvents(firstClip))
        {
            if(evt.functionName!="OnLuBuHit")continue;
            if(evt.intParameter==1)firstHitTime=evt.time;
            if(evt.intParameter==2)secondHitTime=evt.time;
        }
        var unlit=Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if(unlit!=null)
        {
            bodyMaterial=new Material(unlit){hideFlags=HideFlags.HideAndDontSave};
            effect.bodyRenderer.sharedMaterial=bodyMaterial;
            effect.plumeRenderer.sharedMaterial=bodyMaterial;
        }
        effect.ResetEffect();
        var camera=preview.camera;
        camera.orthographic=true;camera.orthographicSize=.95f;
        camera.nearClipPlane=.01f;camera.farClipPlane=50;
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.085f,.13f,.19f,1);
        camera.transform.SetPositionAndRotation(new Vector3(.25f,.48f,-8),Quaternion.identity);
        Seek(Mathf.Min(clock,Total));
    }
    void Tick()
    {
        double now=EditorApplication.timeSinceStartup;
        float delta=Mathf.Clamp((float)(now-previousUpdate),0,.05f);previousUpdate=now;
        if(playing && effect!=null)
        {
            clock+=delta;
            if(clock>Total+.4f){clock=0;effect.ResetEffect();}
            Sample(clock,delta);
            Repaint();
        }
    }
    void Sample(float t,float delta)
    {
        if(effect==null) return;
        float first=wholeCombo&&firstClip!=null?firstClip.length:0;
        if(first>0 && t<first)
        {
            firstClip.SampleAnimation(actor,t);effect.Evaluate(-1,0);
            if(groundImpact!=null)groundImpact.Sample(-1);
            float firstStep=.2f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(3f/12,4f/12,t));
            float secondStep=.2f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(6f/12,7f/12,t));
            actor.transform.position=new Vector3(firstStep+secondStep,0,0);
            if(bladeFlash!=null)
            {
                if(t>=secondHitTime)bladeFlash.Sample(2,t-secondHitTime);
                else bladeFlash.Sample(1,t-firstHitTime);
            }
        }
        else
        {
            actor.transform.position=new Vector3(first>0?.4f:0,0,0);
            effect.SamplePreview(Mathf.Clamp(t-first,0,LuBuThirdAttackFX.Duration),delta);
            if(bladeFlash!=null)bladeFlash.Sample(3,t-first-LuBuThirdAttackFX.ImpactTime);
            if(groundImpact!=null)groundImpact.Sample(t-first-LuBuThirdAttackFX.ImpactTime);
        }
    }
    void Seek(float t)
    {
        clock=t;effect.ResetEffect();
        for(float step=0;step<t;step+=1f/60) Sample(step,1f/60);
        Sample(t,0);Repaint();
    }
    void OnGUI()
    {
        Initialize();
        if(effect==null){EditorGUILayout.HelpBox("Waiting for attack assets to import...",MessageType.Info);return;}
        EditorGUILayout.LabelField("Lu Bu - Three-Hit Combo / Weapon Summon and Dissolve",EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if(GUILayout.Button(playing?"Pause":"Play",GUILayout.Width(80))) playing=!playing;
        if(GUILayout.Button("Restart",GUILayout.Width(100))){clock=0;effect.ResetEffect();playing=true;}
        bool mode=GUILayout.Toggle(wholeCombo,"Full Combo",GUILayout.Width(95));
        if(mode!=wholeCombo){wholeCombo=mode;Seek(0);}
        if(GUILayout.Button("Play Third Attack",GUILayout.Width(150))){wholeCombo=false;Seek(0);playing=true;}
        EditorGUILayout.EndHorizontal();
        float shown=Mathf.Min(clock,Total);
        float next=EditorGUILayout.Slider("Time",shown,0,Total);
        if(Mathf.Abs(next-shown)>.001f){playing=false;Seek(next);}
        EditorGUILayout.BeginHorizontal();
        float offset=wholeCombo&&firstClip!=null?firstClip.length:0;
        if(GUILayout.Button("Summon Weapon")){playing=false;Seek(offset+.4f);}
        if(GUILayout.Button("Windup")){playing=false;Seek(offset+.95f);}
        if(GUILayout.Button("Slam Impact")){playing=false;Seek(offset+LuBuThirdAttackFX.ImpactTime+.02f);}
        if(GUILayout.Button("Ground Impact")){playing=false;Seek(offset+LuBuThirdAttackFX.ImpactTime+.2f);}
        if(GUILayout.Button("Dissolve")){playing=false;Seek(offset+1.92f);}
        EditorGUILayout.EndHorizontal();
        if(wholeCombo){
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Strike 1 Slash")){playing=false;Seek(firstHitTime+.02f);}
            if(GUILayout.Button("Strike 2 Slash")){playing=false;Seek(secondHitTime+.02f);}
            EditorGUILayout.EndHorizontal();
        }
        Rect rect=GUILayoutUtility.GetRect(500,400,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
        if(Event.current.type==EventType.Repaint)
        {
            preview.BeginPreview(rect,GUIStyle.none);
            preview.Render(true);
            Texture texture=preview.EndPreview();
            GUI.DrawTexture(rect,texture,ScaleMode.StretchToFill,false);
        }
        EditorGUILayout.HelpBox("Third hit area: LuBu / AttackRange_Hit3. Use Edit Collider to adjust. Preview only; no player damage.",MessageType.Info);
    }
}
#endif





