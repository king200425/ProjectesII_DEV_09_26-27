using UnityEngine;

[DisallowMultipleComponent]
public sealed class BossTransformationFX : MonoBehaviour
{
    public BossPhaseController boss;
    public Sprite haloSprite;
    public Sprite[] lightningFrames;
    public Material effectMaterial;
    public AudioClip roarClip;
    public AudioClip crackleClip;
    [Header("Persistent phase halo")]
    public Vector2 haloLocalOffset = new Vector2(.035f,.25f);
    [Min(.1f)] public float phaseTwoDiameter = 4.8f;
    [Min(.1f)] public float phaseThreeDiameter = 6.4f;
    public float rotationSpeed = 12f;
    [Range(0,1)] public float haloOpacity = .4f;
    [Header("Transformation burst")]
    [Min(.1f)] public float roarDistortionDuration = 1.2f;
    [Range(0,1)] public float roarAccentOpacity = .18f;
    [Min(.1f)] public float lightningAfterglow = 1f;
    [Range(0,1)] public float soundVolume = .4f;
    public bool shakeCamera = true;
    public SpriteRenderer InnerHalo { get; private set; }
    public SpriteRenderer OuterHalo { get; private set; }
    public bool IsBursting => burstAge < burstDuration;
    public float EffectClock => clock;
    public bool IsAudioPlaying => roarSource != null && (roarSource.isPlaying || crackleSource.isPlaying);
    public int VisibleBolts { get; private set; }
    public ParticleSystem GatheringParticles { get; private set; }
    public ParticleSystem BurstParticles { get; private set; }
    public ParticleSystem AmbientParticles { get; private set; }
    public BossRoarDistortion RoarDistortion { get; private set; }
    public BossRoarAccents RoarAccents { get; private set; }
    public Vector3 HaloWorldCenter => boss != null && boss.bodyRenderer != null
        ? boss.bodyRenderer.transform.TransformPoint(new Vector3(haloLocalOffset.x,haloLocalOffset.y,0)) : transform.position;
    readonly SpriteRenderer[] bolts = new SpriteRenderer[12];
    Transform effectRoot;
    AudioSource roarSource, crackleSource;
    float clock, burstAge = 100, burstDuration, transformationDuration, burstDelay, lightningDelay;
    int burstPhase;
    bool audioPaused, burstEmitted, gatheringEmitted, soundStarted, crackleStarted;

    void OnEnable()
    {
        if (boss == null) boss = GetComponent<BossPhaseController>();
        if (boss == null || boss.bodyRenderer == null) return;
        Initialize();
        boss.TransformationStarted += BeginTransformation;
    }
    void Initialize()
    {
        effectRoot = new GameObject("TransformationEffects").transform;
        effectRoot.SetParent(transform,false);
        InnerHalo = Create("PhaseHalo",haloSprite,-3);
        OuterHalo = Create("OuterPhaseHalo",haloSprite,-4);
        var distortion = new GameObject("RoarSpaceDistortion");distortion.transform.SetParent(effectRoot,false);
        RoarDistortion = distortion.AddComponent<BossRoarDistortion>();
        var accents=new GameObject("RoarAccentLines");accents.transform.SetParent(effectRoot,false);
        RoarAccents=accents.AddComponent<BossRoarAccents>();
        RoarAccents.Initialize(effectMaterial != null ? effectMaterial : boss.bodyRenderer.sharedMaterial,
            boss.bodyRenderer.sortingLayerID,boss.bodyRenderer.sortingOrder+2);
        for (int i=0;i<bolts.Length;i++) bolts[i] = Create("HandLightning",null,6);
        GatheringParticles = CreateParticles("GatheringParticles",false);
        BurstParticles = CreateParticles("TransformationBurstParticles",false);
        AmbientParticles = CreateParticles("HaloEmbers",true);
        roarSource = CreateAudio("TransformationRoar",roarClip,false,soundVolume);
        roarSource.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1800;
        crackleSource = CreateAudio("TransformationCrackle",crackleClip,true,soundVolume*.65f);
    }
    ParticleSystem CreateParticles(string objectName,bool ambient)
    {
        var child = new GameObject(objectName);
        child.transform.SetParent(effectRoot,false);
        var system = child.AddComponent<ParticleSystem>();
        system.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = ambient;main.playOnAwake = false;main.duration = 1;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 160;
        main.startLifetime = ambient ? new ParticleSystem.MinMaxCurve(1.2f,1.8f) : new ParticleSystem.MinMaxCurve(.35f,.7f);
        main.startSize = new ParticleSystem.MinMaxCurve(.025f,.055f);
        main.startSpeed = ambient ? .12f : 0;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1,.15f,.45f),new Color(1,.65f,.7f));
        main.gravityModifier = ambient ? -.01f : 0;
        var emission = system.emission;emission.rateOverTime = 0;
        var shape = system.shape;shape.enabled = ambient;shape.shapeType = ParticleSystemShapeType.Circle;shape.radiusThickness = .04f;
        var color = system.colorOverLifetime;color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(1,.12f,.4f),1)},
            new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.12f),new GradientAlphaKey(.7f,.55f),new GradientAlphaKey(0,1)});
        color.color = gradient;
        var size = system.sizeOverLifetime;size.enabled = true;size.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,.1f));
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = effectMaterial != null ? effectMaterial : boss.bodyRenderer.sharedMaterial;
        renderer.sortingLayerID = boss.bodyRenderer.sortingLayerID;
        renderer.sortingOrder = boss.bodyRenderer.sortingOrder+(ambient ? -2 : 5);
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        if (ambient) system.Play();
        return system;
    }
    SpriteRenderer Create(string objectName,Sprite sprite,int order)
    {
        var child = new GameObject(objectName);
        child.transform.SetParent(effectRoot,false);
        var renderer = child.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = effectMaterial != null ? effectMaterial : boss.bodyRenderer.sharedMaterial;
        renderer.sortingLayerID = boss.bodyRenderer.sortingLayerID;
        renderer.sortingOrder = boss.bodyRenderer.sortingOrder+order;
        renderer.enabled = false;
        return renderer;
    }
    AudioSource CreateAudio(string objectName,AudioClip clip,bool loop,float volume)
    {
        var child = new GameObject(objectName);
        child.transform.SetParent(effectRoot,false);
        var source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;source.clip = clip;source.loop = loop;source.volume = volume;
        source.spatialBlend = 0;source.dopplerLevel = 0;
        return source;
    }
    void BeginTransformation(int phase,float duration)
    {
        burstPhase = phase;burstAge = 0;transformationDuration = Mathf.Max(.01f,duration);
        burstDuration = Mathf.Max(.8f,duration)+Mathf.Max(.1f,lightningAfterglow);
        burstDelay = phase == 2 ? boss.PhaseTwoRoarDelay : 0;
        lightningDelay = phase == 2 ? boss.PhaseTwoHandsDelay : 0;
        burstEmitted = false;gatheringEmitted = false;soundStarted = false;crackleStarted = false;
        effectRoot.position = boss.bodyRenderer.transform.position+Vector3.up*.12f;
        GatheringParticles.Clear();BurstParticles.Clear();roarSource.Stop();crackleSource.Stop();
    }
    void StartTransformationSound()
    {
        soundStarted = true;
        roarSource.pitch = .8f*TimeSlow.WorldScale;
        crackleSource.pitch = TimeSlow.WorldScale;
        roarSource.volume = soundVolume;
        crackleSource.volume = soundVolume*.65f;
        if (roarSource.clip != null) roarSource.Play();
        if (shakeCamera) FindFirstObjectByType<CameraShake>()?.Shake();
    }
    void LateUpdate()
    {
        if (effectRoot == null || boss == null) return;
        if (boss.IsDead)
        {
            HideEffects();roarSource.Stop();crackleSource.Stop();return;
        }
        if (Time.timeScale <= 0)
        {
            if (!audioPaused) { roarSource.Pause();crackleSource.Pause();audioPaused = true; }
            return;
        }
        if (audioPaused) { roarSource.UnPause();crackleSource.UnPause();audioPaused = false; }
        float delta = Time.deltaTime*TimeSlow.WorldScale;
        clock += delta;
        burstAge += delta;
        roarSource.pitch = .8f*TimeSlow.WorldScale;
        crackleSource.pitch = TimeSlow.WorldScale;
        crackleSource.volume = soundVolume*.65f*LightningOpacity;
        effectRoot.position = boss.bodyRenderer.transform.position+Vector3.up*.12f;
        if (IsBursting && !soundStarted && burstAge >= burstDelay) StartTransformationSound();
        if (IsBursting && !crackleStarted && burstAge >= lightningDelay)
        { crackleStarted = true;if (crackleSource.clip != null) crackleSource.Play(); }
        UpdateParticles();
        DrawHalo();
        DrawBurst();
        if (!IsBursting && crackleSource.isPlaying) crackleSource.Stop();
    }
    float LightningOpacity => 1-Mathf.SmoothStep(0,1,Mathf.Clamp01((burstAge-transformationDuration)/Mathf.Max(.1f,lightningAfterglow)));
    void UpdateParticles()
    {
        SetParticleSpeed(GatheringParticles);SetParticleSpeed(BurstParticles);SetParticleSpeed(AmbientParticles);
        var emission = AmbientParticles.emission;
        emission.rateOverTime = boss.CurrentPhase >= 2 ? (boss.CurrentPhase >= 3 ? 10 : 5) : 0;
        var shape = AmbientParticles.shape;
        AmbientParticles.transform.position = HaloWorldCenter;
        shape.radius = (boss.CurrentPhase >= 3 ? phaseThreeDiameter : phaseTwoDiameter)*.48f;
        if (IsBursting && !gatheringEmitted && burstAge >= Mathf.Max(0,burstDelay-.4f))
        {
            gatheringEmitted = true;GatheringParticles.Play();
            for (int i=0;i<36;i++)
            {
                float angle = i*2.399963f,radius = 1.9f+(i%4)*.15f;
                Vector3 direction = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                var particle = new ParticleSystem.EmitParams { position = effectRoot.position+direction*radius,
                    velocity = -direction*(radius/.4f),startLifetime = .4f,startSize = .035f+(i%3)*.012f };
                GatheringParticles.Emit(particle,1);
            }
        }
        if (!IsBursting || burstEmitted || burstAge < burstDelay+.12f) return;
        burstEmitted = true;BurstParticles.Clear();BurstParticles.Play();
        int count = burstPhase >= 3 ? 72 : 48;
        for (int i=0;i<count;i++)
        {
            float angle = i*2.399963f;
            Vector3 direction = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
            var particle = new ParticleSystem.EmitParams { position = effectRoot.position+direction*.2f,
                velocity = direction*(3.5f+(i%5)*.8f),startLifetime = .3f+(i%4)*.1f,startSize = .035f+(i%3)*.015f };
            BurstParticles.Emit(particle,1);
        }
    }
    static void SetParticleSpeed(ParticleSystem system)
    { var main = system.main;main.simulationSpeed = TimeSlow.WorldScale; }
    void DrawHalo()
    {
        bool visible = boss.CurrentPhase >= 2 && haloSprite != null && (!IsBursting || burstAge >= burstDelay);
        InnerHalo.enabled = visible;
        OuterHalo.enabled = visible && boss.CurrentPhase >= 3;
        if (!visible) return;
        InnerHalo.transform.position = HaloWorldCenter;
        OuterHalo.transform.position = HaloWorldCenter;
        float reveal = IsBursting ? Mathf.SmoothStep(0,1,Mathf.Clamp01((burstAge-burstDelay)/.8f)) : 1;
        float pulse = 1+Mathf.Sin(clock*2)*.018f;
        float diameter = boss.CurrentPhase >= 3 ? phaseThreeDiameter*.82f : phaseTwoDiameter;
        SetDiameter(InnerHalo,diameter*pulse*Mathf.Lerp(.25f,1,reveal));
        InnerHalo.transform.localRotation = Quaternion.Euler(0,0,clock*rotationSpeed);
        InnerHalo.color = new Color(1,1,1,haloOpacity*reveal);
        if (OuterHalo.enabled)
        {
            SetDiameter(OuterHalo,phaseThreeDiameter*pulse*Mathf.Lerp(.25f,1,reveal));
            OuterHalo.transform.localRotation = Quaternion.Euler(0,0,-clock*rotationSpeed*.7f+22);
            OuterHalo.color = new Color(1,.65f,.85f,haloOpacity*.8f*reveal);
        }
    }
    static void SetDiameter(SpriteRenderer renderer,float diameter)
    {
        float width = renderer.sprite != null ? renderer.sprite.bounds.size.x : 1;
        renderer.transform.localScale = Vector3.one*(diameter/Mathf.Max(.001f,width));
    }
    void DrawBurst()
    {
        RoarDistortion.Draw(IsBursting ? (burstAge-burstDelay)/Mathf.Max(.1f,roarDistortionDuration) : -1);
        RoarDistortion.protectedWorldRadius=(boss.CurrentPhase>=3?phaseThreeDiameter:phaseTwoDiameter)*.5f+.2f+
            Vector3.Distance(HaloWorldCenter,effectRoot.position);
        RoarAccents.Draw(IsBursting ? (burstAge-burstDelay)/Mathf.Max(.1f,roarDistortionDuration) : -1,
            RoarDistortion.protectedWorldRadius,roarAccentOpacity);
        VisibleBolts = 0;
        for (int i=0;i<bolts.Length;i++)
        {
            bool visible = IsBursting && burstAge >= lightningDelay && lightningFrames != null && lightningFrames.Length > 0 && (int)(burstAge*22+i*1.7f)%4 != 0;
            bolts[i].enabled = visible;
            if (!visible) continue;
            VisibleBolts++;
            Transform hand = HandAnchor(i);
            Vector3 center = hand != null ? hand.position : effectRoot.position;
            float angle = i*2.399963f+Mathf.Floor(burstAge*18)*.9f;
            bolts[i].transform.position = center+new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*(.15f+(i%3)*.1f);
            bolts[i].sprite = lightningFrames[((int)(burstAge*24)+i)%lightningFrames.Length];
            bolts[i].transform.localRotation = Quaternion.Euler(0,0,angle*Mathf.Rad2Deg);
            bolts[i].transform.localScale = Vector3.one*(.75f+(i%3)*.15f);
            bolts[i].color = new Color(1,1,1,.95f*LightningOpacity);
        }
    }
    Transform HandAnchor(int index)
    {
        if (burstPhase >= 3 && boss.fourHandsRoot != null && boss.fourHandsRoot.childCount > 0)
            return boss.fourHandsRoot.GetChild(index%boss.fourHandsRoot.childCount);
        return index%2 == 0 ? boss.leftHand : boss.rightHand;
    }
    void HideEffects()
    {
        InnerHalo.enabled = false;OuterHalo.enabled = false;VisibleBolts = 0;
        RoarDistortion.Hide();
        RoarAccents.Hide();
        foreach (var renderer in bolts) renderer.enabled = false;
        GatheringParticles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        BurstParticles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        AmbientParticles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        burstAge = burstDuration;
    }
    void OnDisable()
    {
        if (boss != null) boss.TransformationStarted -= BeginTransformation;
        if (effectRoot != null) Destroy(effectRoot.gameObject);
        burstAge = 100;burstDuration = 0;audioPaused = false;
    }
}
