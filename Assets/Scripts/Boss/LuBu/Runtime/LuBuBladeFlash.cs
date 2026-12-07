using UnityEngine;

/// <summary>Original Lu Bu claw trails. Visuals only; damage remains in LuBuAttackDamage.</summary>
[DisallowMultipleComponent]
public sealed class LuBuBladeFlash : MonoBehaviour
{
    public SpriteRenderer bodyRenderer;
    [Header("Original slash sprites (edit child transforms to align)")]
    public SpriteRenderer firstSlash;
    public SpriteRenderer secondSlash;
    public SpriteRenderer thirdSlash;
    [Range(.05f,.3f)] public float duration=.13f;
    [Range(0,1)] public float opacity=1;

    Transform visualRoot;
    int currentStrike;
    float bornAt;

    void Cache()
    {
        if(bodyRenderer==null)bodyRenderer=GetComponent<SpriteRenderer>();
        if(visualRoot==null)visualRoot=transform.Find("BladeFlashVisuals");
    }
    void Awake(){Cache();Hide();}
    public void Play(int strike)
    {
        if(!isActiveAndEnabled||strike<1||strike>3)return;
        currentStrike=strike;bornAt=Time.time;Sample(strike,0);
    }
    void LateUpdate()
    {
        if(Application.isPlaying&&currentStrike>0)Sample(currentStrike,Time.time-bornAt);
    }
    public void SyncFacing()
    {
        Cache();
        if(visualRoot!=null)visualRoot.localScale=new Vector3(bodyRenderer!=null&&bodyRenderer.flipX?-1:1,1,1);
    }
    public void Sample(int strike,float age)
    {
        Cache();
        SyncFacing();
        bool show=isActiveAndEnabled&&strike>=1&&strike<=3&&age>=0&&age<duration;
        if(visualRoot!=null)visualRoot.localScale=new Vector3(bodyRenderer!=null&&bodyRenderer.flipX?-1:1,1,1);
        // Keep the original saturated red briefly, then fade without changing the silhouette.
        float alpha=show?opacity*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(duration*.55f,duration,age))):0;
        Apply(firstSlash,show&&strike==1,alpha);
        Apply(secondSlash,show&&strike==2,alpha);
        Apply(thirdSlash,show&&strike==3,alpha);
        if(!show)currentStrike=0;
    }
    void Apply(SpriteRenderer renderer,bool visible,float alpha)
    {
        if(renderer==null)return;
        renderer.enabled=visible;
        renderer.color=new Color(1,1,1,alpha);
        if(bodyRenderer!=null){renderer.sortingLayerID=bodyRenderer.sortingLayerID;renderer.sortingOrder=bodyRenderer.sortingOrder+3;}
    }
    public void Hide(){currentStrike=0;Apply(firstSlash,false,0);Apply(secondSlash,false,0);Apply(thirdSlash,false,0);}
    void OnDisable(){Hide();}
}


