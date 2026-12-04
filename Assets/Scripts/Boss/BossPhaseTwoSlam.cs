using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(20)]
[DisallowMultipleComponent]
public sealed class BossPhaseTwoSlam : MonoBehaviour
{
    public enum Strike { Body,LeftHand,RightHand,BothHands }
    public enum Stage { Idle,BodyDescent,Grounded,HandWindup,HandDescent,HandRecovery,Rising,Recovery,TripleWindup }
    public BossPhaseController boss;
    public BossGroundShockwave shockwavePrefab;
    public Material impactMaterial;
    public AudioClip impactClip;
    public LayerMask groundLayers=1<<3;
    [Header("Body slam and ascent")]
    [Min(.1f)] public float bodyDropSpeed=22f;
    [Min(.1f)] public float riseSeconds=.85f;
    [Min(.1f)] public float groundSearchDistance=20f;
    [Min(0)] public float landingPause=.3f;
    [Header("Hand strikes")]
    [Min(.1f)] public float handWindupSeconds=.42f;
    [Min(.1f)] public float rapidWindupSeconds=.14f;
    [Min(.1f)] public float rapidHandDropSpeed=26f;
    [Min(0)] public float rapidImpactPause=.05f;
    [Min(.1f)] public float rapidRecoverySeconds=.12f;
    [Min(.1f)] public float handLiftHeight=.6f;
    [Min(.1f)] public float handDropSpeed=18f;
    [Min(0)] public float impactPause=.12f;
    [Min(.1f)] public float handRecoverySeconds=.24f;
    [Min(0)] public float betweenHands=.18f;
    [Min(0)] public float betweenDoubleStrikes=.04f;
    [Header("Triple slam warning")]
    [Min(.1f)] public float tripleWindupSeconds=.7f;
    [Min(.1f)] public float tripleWindupHeight=.8f;
    public Stage CurrentStage { get; private set; }
    public bool IsGrounded { get; private set; }
    public int CompletedCycles { get; private set; }
    public event Action<Strike,Vector2> GroundSlammed;
    readonly RaycastHit2D[] floorHits=new RaycastHit2D[32];
    readonly RaycastHit2D[] damageHits=new RaycastHit2D[32];
    readonly HashSet<PlayerHealth> victims=new HashSet<PlayerHealth>();
    Transform visual,left,right;
    SpriteRenderer leftSprite,rightSprite;
    Vector3 home,leftRest,rightRest;
    Quaternion leftRotation,rightRotation;
    Coroutine sequence;
    bool entryStarted;
    Sprite[] chargeFrames;
    BossEyeCharge leftCharge,rightCharge;

    float Delta=>Time.deltaTime*TimeSlow.WorldScale;
    void Awake()
    {
        if(boss==null)boss=GetComponent<BossPhaseController>();
        if(boss==null||boss.bodyRenderer==null)return;
        visual=boss.bodyRenderer.transform;home=visual.localPosition;left=boss.leftHand;right=boss.rightHand;
        if(left!=null){leftRest=left.localPosition;leftRotation=left.localRotation;leftSprite=left.GetComponent<SpriteRenderer>();}
        if(right!=null){rightRest=right.localPosition;rightRotation=right.localRotation;rightSprite=right.GetComponent<SpriteRenderer>();}
        var ranged=GetComponent<BossPhaseOneAttack>();
        chargeFrames=ranged!=null&&ranged.projectilePrefab!=null?ranged.projectilePrefab.frames:Array.Empty<Sprite>();
    }
    void OnEnable(){if(boss==null)boss=GetComponent<BossPhaseController>();if(boss!=null)boss.onDefeated.AddListener(Defeated);}
    void Update()
    {
        if(boss==null||visual==null||left==null||right==null||shockwavePrefab==null)return;
        if(boss.IsDead||boss.IsTransitioning||boss.CurrentPhase!=2)
        {if(sequence!=null)Cancel(!boss.IsDead);return;}
        if(Time.timeScale<=0)return;
        if(!entryStarted&&sequence==null){entryStarted=true;boss.IsPhaseTwoAttacking=true;sequence=StartCoroutine(EntryCombo());}
    }
    IEnumerator EntryCombo()
    {
            boss.IsPhaseTwoAttacking=true;
            CurrentStage=Stage.BodyDescent;
            Bounds bounds=boss.bodyRenderer.bounds;
            float footOffset=bounds.min.y-visual.position.y;
            if(!FindFloor(new Vector2(visual.position.x,bounds.min.y+.3f),Mathf.Max(.4f,boss.bodyCollider!=null?boss.bodyCollider.bounds.size.x:.8f),out Vector2 floor))
            {boss.IsPhaseTwoAttacking=false;CurrentStage=Stage.Idle;sequence=null;yield break;}
            Vector3 target=visual.position;target.y=floor.y+.035f-footOffset;
            victims.Clear();
            while(Vector3.Distance(visual.position,target)>.001f)
            {
                Bounds before=boss.bodyCollider!=null?boss.bodyCollider.bounds:boss.bodyRenderer.bounds;
                Vector3 previous=visual.position;visual.position=Vector3.MoveTowards(previous,target,bodyDropSpeed*Delta);
                Physics2D.SyncTransforms();
                HurtSweep(before,previous,visual.position);yield return null;
            }
            IsGrounded=true;CurrentStage=Stage.Grounded;Impact(floor,Strike.Body,true);
            yield return Wait(landingPause);
            yield return HandStrike(true,false,false);yield return Wait(betweenHands);
            yield return HandStrike(false,true,false);yield return Wait(betweenHands);
            yield return TripleWindup();
            for(int i=0;i<3;i++){yield return HandStrike(true,true,true,i==0);if(i<2)yield return Wait(betweenDoubleStrikes);}
            CurrentStage=Stage.Rising;IsGrounded=false;
            Vector3 grounded=visual.localPosition;float time=0;
            while(time<riseSeconds)
            {time+=Delta;visual.localPosition=Vector3.Lerp(grounded,home,Mathf.SmoothStep(0,1,Mathf.Clamp01(time/riseSeconds)));yield return null;}
            visual.localPosition=home;RestoreHands();CompletedCycles++;
            boss.IsPhaseTwoAttacking=false;CurrentStage=Stage.Idle;sequence=null;
    }
    IEnumerator TripleWindup()
    {
        CurrentStage=Stage.TripleWindup;
        Vector3 startL=left.position,startR=right.position;
        leftCharge=new GameObject("LeftSlamCharge").AddComponent<BossEyeCharge>();
        rightCharge=new GameObject("RightSlamCharge").AddComponent<BossEyeCharge>();
        leftCharge.Initialize(chargeFrames,impactMaterial,boss.bodyRenderer.sortingLayerID,boss.bodyRenderer.sortingOrder+6);
        rightCharge.Initialize(chargeFrames,impactMaterial,boss.bodyRenderer.sortingLayerID,boss.bodyRenderer.sortingOrder+6);
        float time=0;
        while(time<tripleWindupSeconds)
        {
            time+=Delta;float t=Mathf.Clamp01(time/Mathf.Max(.1f,tripleWindupSeconds));
            float lift=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.7f))*tripleWindupHeight;
            left.position=startL+Vector3.up*lift;right.position=startR+Vector3.up*lift;
            leftCharge.Show(left.position,t,time);rightCharge.Show(right.position,t,time);
            yield return null;
        }
        ClearTripleCharge();
    }
    void ClearTripleCharge()
    {
        if(leftCharge!=null){Destroy(leftCharge.gameObject);leftCharge=null;}
        if(rightCharge!=null){Destroy(rightCharge.gameObject);rightCharge=null;}
    }
    IEnumerator HandStrike(bool useLeft,bool useRight,bool rapid,bool prepared=false)
    {
        CurrentStage=Stage.HandWindup;
        Vector3 startL=left.position,startR=right.position;
        Vector3 raisedL=startL+Vector3.up*handLiftHeight,raisedR=startR+Vector3.up*handLiftHeight;
        if(!prepared)yield return MoveHands(useLeft,useRight,raisedL,raisedR,rapid?rapidWindupSeconds:handWindupSeconds,false);
        if(useLeft)left.localRotation=leftRotation*Quaternion.Euler(0,0,-55);
        if(useRight)right.localRotation=rightRotation*Quaternion.Euler(0,0,55);
        Vector2 floorL=default,floorR=default;
        bool hitLeft=useLeft&&FindFloor(new Vector2(left.position.x,leftSprite.bounds.min.y+.3f),.45f,out floorL);
        bool hitRight=useRight&&FindFloor(new Vector2(right.position.x,rightSprite.bounds.min.y+.3f),.45f,out floorR);
        Vector3 targetL=left.position,targetR=right.position;
        if(hitLeft)targetL.y=floorL.y+.035f-(leftSprite.bounds.min.y-left.position.y);
        if(hitRight)targetR.y=floorR.y+.035f-(rightSprite.bounds.min.y-right.position.y);
        float distance=Mathf.Max(hitLeft?Mathf.Abs(targetL.y-left.position.y):0,hitRight?Mathf.Abs(targetR.y-right.position.y):0);
        CurrentStage=Stage.HandDescent;victims.Clear();
        yield return MoveHands(useLeft,useRight,targetL,targetR,Mathf.Max(.06f,distance/(rapid?rapidHandDropSpeed:handDropSpeed)),true);
        if(hitLeft&&hitRight)
        {
            BossSlamImpact.Spawn(floorL,boss.bodyRenderer,impactMaterial,impactClip,false);
            BossSlamImpact.Spawn(floorR,boss.bodyRenderer,impactMaterial,impactClip,false,false);
            Vector2 a=floorL.x<floorR.x?floorL:floorR,b=floorL.x<floorR.x?floorR:floorL;
            Wave(a,-1);Wave(b,1);GroundSlammed?.Invoke(Strike.BothHands,(floorL+floorR)*.5f);Shake();
        }
        else if(hitLeft)Impact(floorL,Strike.LeftHand,false);
        else if(hitRight)Impact(floorR,Strike.RightHand,false);
        yield return Wait(rapid?rapidImpactPause:impactPause);
        CurrentStage=Stage.HandRecovery;
        left.localRotation=leftRotation;right.localRotation=rightRotation;
        yield return MoveHands(useLeft,useRight,left.parent.TransformPoint(leftRest),right.parent.TransformPoint(rightRest),rapid?rapidRecoverySeconds:handRecoverySeconds,false);
        CurrentStage=Stage.Grounded;
    }
    IEnumerator MoveHands(bool useLeft,bool useRight,Vector3 targetL,Vector3 targetR,float duration,bool damage)
    {
        Vector3 startL=left.position,startR=right.position;float time=0;
        while(time<duration)
        {
            float delta=Delta;if(delta<=0){yield return null;continue;}
            time+=delta;float t=Mathf.Clamp01(time/Mathf.Max(.01f,duration));t=damage?t*t:Mathf.SmoothStep(0,1,t);
            Bounds beforeL=leftSprite.bounds,beforeR=rightSprite.bounds;Vector3 previousL=left.position,previousR=right.position;
            if(useLeft)left.position=Vector3.Lerp(startL,targetL,t);if(useRight)right.position=Vector3.Lerp(startR,targetR,t);
            if(damage){if(useLeft)HurtSweep(beforeL,previousL,left.position);if(useRight)HurtSweep(beforeR,previousR,right.position);}
            yield return null;
        }
    }
    void HurtSweep(Bounds bounds,Vector3 previous,Vector3 current)
    {
        float distance=Vector3.Distance(previous,current);if(distance<=0)return;
        var filter=new ContactFilter2D {useTriggers=true};
        int count=Physics2D.BoxCast(bounds.center,(Vector2)bounds.size*.85f,0,((Vector2)(current-previous)).normalized,filter,damageHits,distance);
        for(int i=0;i<count;i++)
        {
            var collider=damageHits[i].collider;if(collider==null)continue;
            var health=collider.GetComponentInParent<PlayerHealth>();
            if(health!=null&&victims.Add(health))health.TakeDamage();
        }
    }
    bool FindFloor(Vector2 origin,float width,out Vector2 point)
    {
        var filter=new ContactFilter2D {useLayerMask=true,layerMask=groundLayers,useTriggers=false};
        int count=Physics2D.BoxCast(origin,new Vector2(width,.05f),0,Vector2.down,filter,floorHits,groundSearchDistance);
        float nearest=float.PositiveInfinity;point=default;
        for(int i=0;i<count;i++)
        {
            var hit=floorHits[i];if(hit.collider==null||hit.normal.y<.6f||hit.collider.transform.IsChildOf(transform))continue;
            if(hit.distance<nearest){nearest=hit.distance;point=new Vector2(origin.x,hit.point.y);}
        }
        return !float.IsPositiveInfinity(nearest);
    }
    void Impact(Vector2 position,Strike strike,bool heavy)
    {
        BossSlamImpact.Spawn(position,boss.bodyRenderer,impactMaterial,impactClip,heavy);
        Wave(position+Vector2.left*.15f,-1);Wave(position+Vector2.right*.15f,1);
        GroundSlammed?.Invoke(strike,position);Shake();
    }
    void Wave(Vector2 point,float direction)
    {var wave=Instantiate(shockwavePrefab);wave.groundLayers=groundLayers;wave.Launch(point,direction,boss);}
    void Shake(){FindFirstObjectByType<CameraShake>()?.Shake();}
    IEnumerator Wait(float duration){float time=0;while(time<duration){time+=Delta;yield return null;}}
    void RestoreHands()
    {
        if(left!=null){left.localPosition=leftRest;left.localRotation=leftRotation;}
        if(right!=null){right.localPosition=rightRest;right.localRotation=rightRotation;}
    }
    void Cancel(bool restoreBody)
    {
        if(sequence!=null)StopCoroutine(sequence);sequence=null;
        ClearTripleCharge();
        RestoreHands();if(restoreBody&&visual!=null)visual.localPosition=home;
        if(boss!=null)boss.IsPhaseTwoAttacking=false;
        IsGrounded=false;CurrentStage=Stage.Idle;
    }
    void Defeated(){Cancel(false);}
    void OnDisable(){if(boss!=null)boss.onDefeated.RemoveListener(Defeated);Cancel(boss!=null&&!boss.IsDead);}
}
