using UnityEngine;

/// <summary>Two layered original sprite sequences anchored at the slam point.</summary>
[DisallowMultipleComponent]
public sealed class LuBuGroundImpactFX : MonoBehaviour
{
    public SpriteRenderer bodyRenderer;
    public Transform facingRoot;
    public Transform placement;
    public SpriteRenderer flame;
    public SpriteRenderer burst;
    public Sprite[] flameFrames;
    public Sprite[] burstFrames;
    [Range(8,40)] public float framesPerSecond=20;
    public Color burstTint=new Color(1,.93f,.75f,1);
    bool active;
    float bornAt;
    Vector3 anchorPosition;
    Quaternion anchorRotation;
    float facing=1;

    public float Duration=>Mathf.Max(flameFrames!=null?flameFrames.Length:0,burstFrames!=null?burstFrames.Length:0)/Mathf.Max(1,framesPerSecond);
    void Awake(){Hide();}
    public void Play()
    {
        if(!isActiveAndEnabled)return;
        active=true;bornAt=Time.time;anchorPosition=transform.position;anchorRotation=transform.rotation;
        facing=bodyRenderer!=null&&bodyRenderer.flipX?-1:1;
        Sample(0);
    }
    void LateUpdate()
    {
        if(Application.isPlaying&&active){float age=Time.time-bornAt;Sample(age);if(age>=Duration)active=false;}
    }
    public void Sample(float age)
    {
        if(facingRoot==null)return;
        if(Application.isPlaying&&active){facingRoot.SetPositionAndRotation(anchorPosition,anchorRotation);}
        else{facingRoot.localPosition=Vector3.zero;facingRoot.localRotation=Quaternion.identity;facing=bodyRenderer!=null&&bodyRenderer.flipX?-1:1;}
        facingRoot.localScale=new Vector3(facing,1,1);
        int frame=age>=0?Mathf.FloorToInt(age*framesPerSecond):-1;
        Apply(flame,flameFrames,frame,Color.white,1);
        Apply(burst,burstFrames,frame,burstTint,2);
    }
    void Apply(SpriteRenderer renderer,Sprite[] frames,int frame,Color tint,int order)
    {
        if(renderer==null)return;
        bool show=frames!=null&&frame>=0&&frame<frames.Length;
        renderer.enabled=show;
        if(!show)return;
        renderer.sprite=frames[frame];renderer.color=tint;
        if(bodyRenderer!=null){renderer.sortingLayerID=bodyRenderer.sortingLayerID;renderer.sortingOrder=bodyRenderer.sortingOrder+order;}
    }
    public void Hide(){active=false;if(flame!=null)flame.enabled=false;if(burst!=null)burst.enabled=false;}
    void OnDisable(){Hide();}
}
