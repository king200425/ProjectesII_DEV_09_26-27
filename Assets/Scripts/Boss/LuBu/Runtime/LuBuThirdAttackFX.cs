using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class LuBuThirdAttackFX : MonoBehaviour
{
    public const float Duration = 56f / 24f;
    public const float SummonStart = 3f / 24f;
    public const float SummonEnd = 15f / 24f;
    public const float SwingStart = 26f / 24f;
    public const float ImpactTime = 29f / 24f;
    public const float RecoveryStart = 35f / 24f;
    public const float DissolveStart = 42f / 24f;
    public const float GoneTime = 51f / 24f;

    [Header("Third strike")]
    public AnimationClip thirdClip;
    public SpriteRenderer bodyRenderer;
    public SpriteRenderer weaponRenderer;
    public SpriteRenderer plumeRenderer;
    public Sprite[] plumeFrames;
    public ParticleSystem summonParticles;
    public ParticleSystem dissolveParticles;
    public ParticleSystem impactParticles;
    [Header("Weapon proportions")]
    [Range(.5f,2f)] public float weaponScale = 1.2f;
    [Header("Ground contact")]
    [Range(-125f,-70f)] public float impactAngle = -98f;
    [Min(0)] public float groundClearance = .025f;
    public bool impactParticlesEnabled = false;
    [Header("Pixel particles")]
    [Range(20,300)] public float particlesPerSecond = 130;
    [Range(.005f,.06f)] public float particleSize = .015f;
    public Color summonColor = new Color(1,.74f,.25f,1);

    Animator animator;
    LuBuAttackDamage damage;
    MaterialPropertyBlock block;
    readonly List<Vector2> weaponPixels = new List<Vector2>();
    readonly List<Color> weaponColors = new List<Color>();
    readonly System.Random random = new System.Random(4103);
    float lastTime = -1, emissionCarry;
    bool active;
    static readonly int Reveal = Shader.PropertyToID("_Reveal");

    void Awake() { Cache(); HideWeapon(); }
    void Cache()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (damage == null) damage = GetComponent<LuBuAttackDamage>();
        if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();
        if (block == null) block = new MaterialPropertyBlock();
        if (weaponPixels.Count != 0 || weaponRenderer == null || weaponRenderer.sprite == null) return;
        Sprite sprite = weaponRenderer.sprite;
        Texture2D texture = sprite.texture;
        Color32[] pixels = texture.GetPixels32();
        Rect rect = sprite.rect;
        for (int y=0;y<(int)rect.height;y++)
        for (int x=0;x<(int)rect.width;x++)
        {
            Color32 color = pixels[((int)rect.y+y)*texture.width+(int)rect.x+x];
            if (color.a < 128) continue;
            weaponPixels.Add((new Vector2(x+.5f,y+.5f)-sprite.pivot)/sprite.pixelsPerUnit);
            weaponColors.Add(color);
        }
    }

    [ContextMenu("Play full three-hit combo (Play Mode)")]
    public void PlayCombo()
    {
        if (!Application.isPlaying) return;
        Cache();
        if (animator == null || IsAttacking()) return;
        animator.SetTrigger("Attack");
    }

    [ContextMenu("Play third attack (Play Mode)")]
    public void PlayThirdAttack()
    {
        if (!Application.isPlaying) return;
        Cache();
        if (animator != null) animator.Play("LuBu_Attack3",0,0);
    }

    bool IsAttacking()
    {
        var state=animator.GetCurrentAnimatorStateInfo(0);
        return state.IsName("LuBu_Attack") || state.IsName("LuBu_Attack3");
    }

    public void OnLuBuThirdBegin()
    {
        Cache(); active=true; ResetEffect();
    }
    public void OnLuBuThirdImpact()
    {
        Cache();
        if (Application.isPlaying) GetComponent<LuBuGroundImpactFX>()?.Play();
        if (Application.isPlaying && damage != null) damage.OnLuBuHit(3);
        EmitImpact();
    }
    public void OnLuBuThirdEnd() { HideWeapon(); }

    void LateUpdate()
    {
        if (!Application.isPlaying) return;
        Cache();
        if (animator == null) return;
        var state=animator.GetCurrentAnimatorStateInfo(0);
        if (state.IsName("LuBu_Attack3"))
        {
            float t=state.normalizedTime*(thirdClip!=null?thirdClip.length:Duration);
            if (!active) { active=true; ResetEffect(); }
            Evaluate(t, Mathf.Max(0,t-lastTime)); lastTime=t;
        }
        else if (active) { active=false; HideWeapon(); }
    }

    float Random(float min,float max) { return Mathf.Lerp(min,max,(float)random.NextDouble()); }
    static float Smooth(float start,float end,float time)
    { return Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,time)); }

    public void Evaluate(float time,float delta)
    {
        Cache();
        if (weaponRenderer==null) return;
        bool show=time>=SummonStart && time<GoneTime;
        weaponRenderer.enabled=show;
        if (plumeRenderer!=null)
        {
            plumeRenderer.enabled=show;
            if (plumeFrames!=null && plumeFrames.Length>0)
                plumeRenderer.sprite=plumeFrames[Mathf.FloorToInt(Mathf.Max(0,time)*10)%plumeFrames.Length];
            plumeRenderer.flipX=bodyRenderer.flipX;
            float drop=(time>=ImpactTime?1:0)*(1-Smooth(RecoveryStart,DissolveStart,time));
            plumeRenderer.transform.localPosition=new Vector3(0,-.045f*drop,0);
        }
        Transform rig=weaponRenderer.transform.parent;
        rig.localScale=new Vector3(bodyRenderer.flipX?-1:1,1,1);
        Vector2 grip=new Vector2(.17f,.42f);
        float angle=0;
        Vector2 impactGrip=ImpactGrip();
        if(time>=SummonEnd && time<ImpactTime)
        {
            float raise=Smooth(SummonEnd,SummonEnd+.17f,time);
            grip=Vector2.Lerp(grip,new Vector2(.07f,.57f),raise);
            angle=Mathf.Lerp(0,60,raise);
        }
        else if(time>=ImpactTime && time<RecoveryStart)
        {
            // Hold the raised pose, then cut straight to the ground-contact pose.
            grip=impactGrip;
            angle=impactAngle;
        }
        else if(time>=RecoveryStart)
        {
            float recover=Smooth(RecoveryStart,DissolveStart,time);
            grip=Vector2.Lerp(impactGrip,grip,recover);
            angle=Mathf.Lerp(impactAngle,0,recover);
        }
        weaponRenderer.transform.localPosition=grip;
        weaponRenderer.transform.localRotation=Quaternion.Euler(0,0,angle);
        weaponRenderer.transform.localScale=Vector3.one*weaponScale;
        float reveal=time<SummonEnd?Mathf.InverseLerp(SummonStart,SummonEnd,time):
            time<DissolveStart?1:1-Mathf.InverseLerp(DissolveStart,GoneTime,time);
        weaponRenderer.GetPropertyBlock(block);block.SetFloat(Reveal,reveal);weaponRenderer.SetPropertyBlock(block);
        bool gathering=time>SummonStart && time<SummonEnd;
        bool dispersing=time>DissolveStart && time<GoneTime;
        if(delta>0 && (gathering||dispersing))
        {
            emissionCarry+=particlesPerSecond*delta;
            int count=Mathf.Min(20,Mathf.FloorToInt(emissionCarry));emissionCarry-=count;
            EmitWeapon(count,gathering);
        }
    }

    Vector2 ImpactGrip()
    {
        float bottom=float.PositiveInfinity;
        Quaternion rotation=Quaternion.Euler(0,0,impactAngle);
        foreach(Vector2 point in weaponPixels)
            bottom=Mathf.Min(bottom,(rotation*(Vector3)(point*weaponScale)).y);
        if(float.IsPositiveInfinity(bottom))return new Vector2(.12f,.12f);
        return new Vector2(.12f,groundClearance-bottom);
    }

    public Vector2 SlamGrip { get { Cache(); return ImpactGrip(); } }

    void EmitWeapon(int count,bool inward)
    {
        var system=inward?summonParticles:dissolveParticles;
        if(system==null || weaponPixels.Count==0) return;
        if(!system.isPlaying) system.Play(false);
        for(int i=0;i<count;i++)
        {
            int index=random.Next(weaponPixels.Count);
            Vector3 point=weaponRenderer.transform.TransformPoint(weaponPixels[index]);
            Vector3 spread=new Vector3(Random(-.18f,.18f),Random(-.10f,.20f),0);
            float life=Random(.20f,.38f);
            var particle=new ParticleSystem.EmitParams {
                position=inward?point+spread:point,
                velocity=inward?-spread/life:new Vector3(Random(-.25f,.25f),Random(.12f,.48f),0),
                startLifetime=life,startSize=particleSize*Random(.7f,1.5f),
                startColor=Color.Lerp(weaponColors[index],summonColor,.7f)
            };
            system.Emit(particle,1);
        }
    }

    void EmitImpact()
    {
        if(!impactParticlesEnabled || impactParticles==null) return;
        if(!impactParticles.isPlaying) impactParticles.Play(false);
        float sign=bodyRenderer!=null&&bodyRenderer.flipX?-1:1;
        Vector3 point=transform.TransformPoint(new Vector3(.8f*sign,.025f,0));
        for(int i=0;i<24;i++)
        {
            var particle=new ParticleSystem.EmitParams {
                position=point+new Vector3(Random(-.05f,.05f),0,0),
                velocity=new Vector3(Random(-.85f,.85f),Random(.15f,.7f),0),
                startLifetime=Random(.16f,.32f),startSize=Random(.012f,.026f),
                startColor=i%3==0?new Color(.55f,.49f,.42f):summonColor
            };
            impactParticles.Emit(particle,1);
        }
    }

    public void ResetEffect()
    {
        Cache(); lastTime=-1;emissionCarry=0;
        GetComponent<LuBuGroundImpactFX>()?.Hide();
        foreach(var system in new[]{summonParticles,dissolveParticles,impactParticles})
            if(system!=null) system.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        HideWeapon();
    }
    void HideWeapon()
    {
        if(weaponRenderer!=null) weaponRenderer.enabled=false;
        if(plumeRenderer!=null) plumeRenderer.enabled=false;
    }
    void OnDisable() { active=false;HideWeapon(); }

#if UNITY_EDITOR
    public void SamplePreview(float time,float delta)
    {
        if(thirdClip!=null) thirdClip.SampleAnimation(gameObject,Mathf.Clamp(time,0,Duration));
        if(lastTime<ImpactTime && time>=ImpactTime) EmitImpact();
        Evaluate(time,delta);lastTime=time;
        foreach(var system in new[]{summonParticles,dissolveParticles,impactParticles})
            if(system!=null && delta>0) system.Simulate(delta,false,false,true);
    }
#endif
}



