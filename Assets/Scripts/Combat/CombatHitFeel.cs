using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Centralized 6-layer Hit-Feel manager (顿帧 / 震屏 / 闪白 / 击退 / 粒子与伤害数字 / 分层音效).
/// Auto-creates itself on first use with zero manual scene setup required.
/// </summary>
public sealed class CombatHitFeel : MonoBehaviour
{
    static CombatHitFeel instance;
    public static CombatHitFeel Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("CombatHitFeel_Runtime");
                instance = go.AddComponent<CombatHitFeel>();
            }
            return instance;
        }
    }

    sealed class DamagePopup
    {
        public RectTransform rect;
        public Text text;
        public Vector3 worldPos;
        public Vector3 velocity;
        public Color baseColor;
        public float age;
        public float lifetime;
        public bool active;
    }

    Coroutine hitStopCoroutine;
    Coroutine slowMoCoroutine;
    Coroutine enemySlowCoroutine;
    bool inHitStop;
    bool inSlowMo;
    float currentSlowMoScale = 1f;
    float defaultFixedDeltaTime = 0.02f;

    public static bool IsInSlowMo => instance != null && instance.inSlowMo;
    public static bool IsInHitStop => instance != null && instance.inHitStop;
    /// <summary>Extra time scale multiplier applied ONLY to enemies/bosses so the player recovers first!</summary>
    public static float EnemyTimeScale { get; private set; } = 1f;

    ParticleSystem hitSparkSystem;
    AudioSource audioSource;
    AudioClip whooshClip;
    AudioClip lightHitClip;
    AudioClip heavyHitClip;
    AudioClip perfectDodgeClip;
    AudioClip staggerBreakClip;

    Canvas popupCanvas;
    Font popupFont;
    Camera mainCam;
    readonly List<DamagePopup> popups = new List<DamagePopup>();

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        defaultFixedDeltaTime = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
        SetupAudio();
        SetupHitSparks();
        SetupPopupCanvas();
    }

    void OnDestroy()
    {
        EnemyTimeScale = 1f;
        if (inHitStop || inSlowMo)
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = defaultFixedDeltaTime;
        }
        if (instance == this) instance = null;
    }

    void Update()
    {
        UpdateDamagePopups(Time.unscaledDeltaTime);
    }

    bool IsExternallyPaused => !inHitStop && !inSlowMo && Time.timeScale <= 0f;

    void ApplyCompositeTimeScale()
    {
        if (inHitStop)
        {
            Time.timeScale = 0f;
        }
        else if (inSlowMo)
        {
            Time.timeScale = Mathf.Clamp(currentSlowMoScale, 0.05f, 1f);
            Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale;
        }
        else
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = defaultFixedDeltaTime;
        }
    }

    // ==================== 01. HIT STOP & SLOW-MO (统一时间流速管理，永不冲突) ====================
    public static void HitStop(float duration)
    {
        if (duration <= 0f) return;
        Instance.StartHitStop(duration);
    }

    public static void SlowMo(float scale, float holdDuration, float recoverDuration)
    {
        if (holdDuration <= 0f && recoverDuration <= 0f) return;
        Instance.StartSlowMo(scale, holdDuration, recoverDuration);
    }

    /// <summary>
    /// Decoupled Perfect Dodge time dilation:
    /// 1. Global time snaps to initialScale (0.1x), then smoothly ramps back to 1.0x (releasing coiled momentum).
    /// 2. EnemyTimeScale stays slowed longer after the player recovers, granting an extra counter window!
    /// </summary>
    public static void DecoupledPerfectDodgeSlowMo(
        float initialScale = 0.1f,
        float snapHold = 0.10f,
        float playerRampDuration = 0.28f,
        float enemySlowScale = 0.22f,
        float enemyExtraHold = 0.50f,
        float enemyRampDuration = 0.25f)
    {
        Instance.StartDecoupledSlowMo(initialScale, snapHold, playerRampDuration, enemySlowScale, enemyExtraHold, enemyRampDuration);
    }

    void StartDecoupledSlowMo(
        float initialScale,
        float snapHold,
        float playerRampDuration,
        float enemySlowScale,
        float enemyExtraHold,
        float enemyRampDuration)
    {
        if (IsExternallyPaused) return;
        if (slowMoCoroutine != null) StopCoroutine(slowMoCoroutine);
        if (enemySlowCoroutine != null) StopCoroutine(enemySlowCoroutine);

        slowMoCoroutine = StartCoroutine(SlowMoRoutine(initialScale, snapHold, playerRampDuration));
        enemySlowCoroutine = StartCoroutine(EnemyDecoupledSlowRoutine(
            snapHold + playerRampDuration, enemySlowScale, enemyExtraHold, enemyRampDuration));
    }

    IEnumerator EnemyDecoupledSlowRoutine(float playerPhaseDuration, float enemySlowScale, float extraHold, float rampDuration)
    {
        // While global Time.timeScale is already ramping from 0.1 -> 1.0, keep enemy scale synced down smoothly
        // so enemies transition seamlessly into enemySlowScale as the player hits 1.0x full speed.
        float targetEnemy = Mathf.Clamp(enemySlowScale, 0.05f, 1f);
        float elapsed = 0f;
        float wait = Mathf.Max(0.01f, playerPhaseDuration);
        while (elapsed < wait)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / wait);
            // Smoothly blend EnemyTimeScale from 1.0 down to targetEnemy as global timeScale climbs back to 1.0.
            EnemyTimeScale = Mathf.Lerp(1f, targetEnemy, t);
            yield return null;
        }

        EnemyTimeScale = targetEnemy;
        if (extraHold > 0f)
            yield return new WaitForSecondsRealtime(extraHold);

        float ramp = Mathf.Max(0.01f, rampDuration);
        elapsed = 0f;
        while (elapsed < ramp)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / ramp);
            EnemyTimeScale = Mathf.Lerp(targetEnemy, 1f, t * t);
            yield return null;
        }

        EnemyTimeScale = 1f;
        enemySlowCoroutine = null;
    }

    void StartHitStop(float duration)
    {
        if (IsExternallyPaused) return;
        if (hitStopCoroutine != null) StopCoroutine(hitStopCoroutine);
        hitStopCoroutine = StartCoroutine(HitStopRoutine(duration));
    }

    IEnumerator HitStopRoutine(float duration)
    {
        inHitStop = true;
        ApplyCompositeTimeScale();
        yield return new WaitForSecondsRealtime(duration);
        inHitStop = false;
        hitStopCoroutine = null;
        ApplyCompositeTimeScale();
    }

    void StartSlowMo(float scale, float holdDuration, float recoverDuration)
    {
        if (IsExternallyPaused) return;
        if (slowMoCoroutine != null) StopCoroutine(slowMoCoroutine);
        slowMoCoroutine = StartCoroutine(SlowMoRoutine(scale, holdDuration, recoverDuration));
    }

    IEnumerator SlowMoRoutine(float scale, float holdDuration, float recoverDuration)
    {
        inSlowMo = true;
        float targetScale = Mathf.Clamp(scale, 0.05f, 1f);
        currentSlowMoScale = targetScale;
        ApplyCompositeTimeScale();

        if (holdDuration > 0f)
            yield return new WaitForSecondsRealtime(holdDuration);

        float recover = Mathf.Max(0.01f, recoverDuration);
        float elapsed = 0f;
        while (elapsed < recover)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / recover);
            currentSlowMoScale = Mathf.Lerp(targetScale, 1f, t * t);
            ApplyCompositeTimeScale();
            yield return null;
        }

        inSlowMo = false;
        currentSlowMoScale = 1f;
        slowMoCoroutine = null;
        ApplyCompositeTimeScale();
    }

    // ==================== 05A. HIT SPARKS (受击像素火花) ====================
    public static void SpawnHitSparks(Vector3 worldPos, float hitDirX, bool isHeavy)
    {
        Instance.EmitSparks(worldPos, hitDirX, isHeavy);
    }

    void SetupHitSparks()
    {
        var go = new GameObject("CombatHitFeel_Sparks");
        go.transform.SetParent(transform, false);
        hitSparkSystem = go.AddComponent<ParticleSystem>();
        hitSparkSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = hitSparkSystem.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.gravityModifier = 0.65f;
        main.maxParticles = 200;
        main.startLifetime = 0.25f;
        main.startSpeed = 0f;
        main.startSize = 0.07f;

        var emission = hitSparkSystem.emission;
        emission.enabled = false;
        var shape = hitSparkSystem.shape;
        shape.enabled = false;

        var colOverLife = hitSparkSystem.colorOverLifetime;
        colOverLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) }
        );
        colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

        var r = hitSparkSystem.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        Shader glow = Shader.Find("Effects/Sprite Additive Glow");
        r.sharedMaterial = new Material(glow != null ? glow : Shader.Find("Sprites/Default"));
        if (glow != null) r.sharedMaterial.SetFloat("_GlowIntensity", 2.2f);
        r.sortingOrder = 22;
    }

    void EmitSparks(Vector3 worldPos, float hitDirX, bool isHeavy)
    {
        if (hitSparkSystem == null) return;
        float dir = Mathf.Abs(hitDirX) > 0.01f ? Mathf.Sign(hitDirX) : 1f;
        int count = isHeavy ? 22 : 11;

        for (int i = 0; i < count; i++)
        {
            Color c = isHeavy
                ? (i % 3 == 0 ? Color.white : (i % 2 == 0 ? new Color(1f, 0.78f, 0.25f, 1f) : new Color(0.95f, 0.42f, 1f, 1f)))
                : (i % 3 == 0 ? Color.white : new Color(1f, 0.85f, 0.42f, 1f));

            float speed = isHeavy ? Random.Range(3.2f, 8.5f) : Random.Range(2.2f, 5.8f);
            float spreadY = Random.Range(-0.55f, 0.85f);
            Vector3 vel = new Vector3(dir * speed * Random.Range(0.55f, 1.25f), speed * spreadY, 0f);

            var emit = new ParticleSystem.EmitParams
            {
                position = worldPos + new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(-0.18f, 0.18f), 0f),
                velocity = vel,
                startLifetime = Random.Range(0.14f, isHeavy ? 0.34f : 0.24f),
                startSize = Random.Range(0.055f, isHeavy ? 0.12f : 0.09f),
                startColor = c
            };
            hitSparkSystem.Emit(emit, 1);
        }
    }

    // ==================== 05B. FLOATING DAMAGE NUMBERS (伤害数字) ====================
    public static void SpawnDamageNumber(Vector3 worldPos, float amount, bool isHeavy, bool isStaggerBonus)
    {
        Instance.ShowDamagePopup(worldPos, Mathf.RoundToInt(amount), isHeavy, isStaggerBonus);
    }

    void SetupPopupCanvas()
    {
        var go = new GameObject("CombatHitFeel_DamageCanvas");
        go.transform.SetParent(transform, false);
        popupCanvas = go.AddComponent<Canvas>();
        popupCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        popupCanvas.sortingOrder = 60;

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        popupFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    void ShowDamagePopup(Vector3 worldPos, int damage, bool isHeavy, bool isStaggerBonus)
    {
        if (popupCanvas == null) return;
        if (mainCam == null) mainCam = Camera.main;

        DamagePopup p = null;
        for (int i = 0; i < popups.Count; i++)
        {
            if (!popups[i].active) { p = popups[i]; break; }
        }

        if (p == null)
        {
            var go = new GameObject("DmgNum");
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(popupCanvas.transform, false);
            rt.sizeDelta = new Vector2(220f, 70f);
            var txt = go.AddComponent<Text>();
            txt.font = popupFont;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.92f);
            outline.effectDistance = new Vector2(2f, -2f);
            p = new DamagePopup { rect = rt, text = txt };
            popups.Add(p);
        }

        bool big = isHeavy || isStaggerBonus;
        p.worldPos = worldPos + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.15f, 0.45f), 0f);
        p.velocity = new Vector3(Random.Range(-0.8f, 0.8f), big ? 2.6f : 1.9f, 0f);
        p.text.text = big ? $"{damage}!" : damage.ToString();
        p.text.fontSize = big ? 44 : 30;
        p.baseColor = isStaggerBonus
            ? new Color(1f, 0.84f, 0.22f, 1f)
            : (isHeavy ? new Color(1f, 0.56f, 0.96f, 1f) : new Color(0.97f, 0.97f, 0.97f, 1f));
        p.text.color = p.baseColor;
        p.age = 0f;
        p.lifetime = big ? 0.72f : 0.55f;
        p.active = true;
        p.rect.gameObject.SetActive(true);
    }

    void UpdateDamagePopups(float dt)
    {
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null) return;

        for (int i = 0; i < popups.Count; i++)
        {
            DamagePopup p = popups[i];
            if (!p.active) continue;

            p.age += dt;
            if (p.age >= p.lifetime)
            {
                p.active = false;
                p.rect.gameObject.SetActive(false);
                continue;
            }

            p.velocity.y -= 4.2f * dt;
            p.worldPos += p.velocity * dt;

            Vector3 screenPos = mainCam.WorldToScreenPoint(p.worldPos);
            p.rect.position = screenPos;

            float t = p.age / p.lifetime;
            float popScale = t < 0.15f ? Mathf.Lerp(1.35f, 1.0f, t / 0.15f) : 1.0f;
            p.rect.localScale = Vector3.one * popScale;

            Color c = p.baseColor;
            c.a = t > 0.55f ? Mathf.Lerp(1f, 0f, (t - 0.55f) / 0.45f) : 1f;
            p.text.color = c;
        }
    }

    // ==================== 06. LAYERED PROCEDURAL SFX (分层打击音效) ====================
    public static void PlaySlashWhoosh() => Instance.PlayClip(Instance.whooshClip, 0.28f, Random.Range(0.92f, 1.12f));
    public static void PlayHitImpact(bool isHeavy) => Instance.PlayClip(isHeavy ? Instance.heavyHitClip : Instance.lightHitClip, isHeavy ? 0.55f : 0.40f, Random.Range(0.93f, 1.08f));
    public static void PlayPerfectDodgeChime() => Instance.PlayClip(Instance.perfectDodgeClip, 0.45f, 1.0f);
    public static void PlayStaggerBreak() => Instance.PlayClip(Instance.staggerBreakClip, 0.55f, 1.0f);

    void PlayClip(AudioClip clip, float volume, float pitch)
    {
        if (audioSource == null || clip == null) return;
        audioSource.pitch = pitch;
        audioSource.PlayOneShot(clip, volume);
    }

    void SetupAudio()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        whooshClip = BuildWhooshClip();
        lightHitClip = BuildHitClip(isHeavy: false);
        heavyHitClip = BuildHitClip(isHeavy: true);
        perfectDodgeClip = BuildPerfectDodgeClip();
        staggerBreakClip = BuildChimeClip(520f, 260f, 0.36f);
    }

    static AudioClip BuildPerfectDodgeClip()
    {
        // 3-layer Perfect Dodge SFX: sub-bass time-drop + crisp crystalline chime ("叮!") + sharp air-slice whoosh.
        const int sr = 22050;
        float dur = 0.38f;
        int len = (int)(sr * dur);
        float[] data = new float[len];
        var rng = new System.Random(777);
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / len;
            float time = (float)i / sr;
            float attack = Mathf.Min(1f, i / 90f);

            // Layer 1: Low-frequency time-slow drop ("嗡——")
            float subFreq = Mathf.Lerp(145f, 44f, Mathf.Pow(t, 0.65f));
            float sub = Mathf.Sin(2f * Mathf.PI * subFreq * time) * Mathf.Exp(-t * 3.8f) * 0.55f;

            // Layer 2: Bright crystalline bell chime ("叮!")
            float chimeEnv = Mathf.Exp(-t * 6.5f) * attack;
            float chime = (Mathf.Sin(2f * Mathf.PI * 1046f * time) * 0.55f
                         + Mathf.Sin(2f * Mathf.PI * 1568f * time) * 0.45f
                         + Mathf.Sin(2f * Mathf.PI * 2093f * time) * 0.25f) * chimeEnv * 0.45f;

            // Layer 3: Sharp initial air-slice whoosh ("唰!")
            float n = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, n, 0.35f);
            float slice = lp * Mathf.Exp(-t * 18f) * 0.38f;

            data[i] = Mathf.Clamp((sub + chime + slice) * attack, -1f, 1f);
        }

        var clip = AudioClip.Create("SFX_PerfectDodge", len, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip BuildWhooshClip()
    {
        const int sr = 22050;
        int len = (int)(sr * 0.11f);
        float[] data = new float[len];
        var rng = new System.Random(101);
        float lp = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / len;
            float env = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.4f);
            float n = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, n, 0.18f + 0.25f * (1f - t));
            data[i] = lp * env * 0.7f;
        }
        var clip = AudioClip.Create("SFX_SlashWhoosh", len, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip BuildHitClip(bool isHeavy)
    {
        const int sr = 22050;
        float dur = isHeavy ? 0.24f : 0.12f;
        int len = (int)(sr * dur);
        float[] data = new float[len];
        var rng = new System.Random(isHeavy ? 303 : 202);
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / len;
            float time = (float)i / sr;
            // Low punch thump + metallic transient crunch
            float freq = isHeavy ? Mathf.Lerp(150f, 38f, t) : Mathf.Lerp(260f, 85f, t);
            float punch = Mathf.Sin(2f * Mathf.PI * freq * time) * Mathf.Exp(-t * (isHeavy ? 6f : 11f));
            float metal = Mathf.Sin(2f * Mathf.PI * (isHeavy ? 920f : 1380f) * time) * Mathf.Exp(-t * 18f) * 0.35f;
            float crunch = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * (isHeavy ? 12f : 22f)) * 0.55f;
            data[i] = Mathf.Clamp((punch * 0.75f + metal + crunch), -1f, 1f);
        }
        var clip = AudioClip.Create(isHeavy ? "SFX_HeavyHit" : "SFX_LightHit", len, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip BuildChimeClip(float f1, float f2, float dur)
    {
        const int sr = 22050;
        int len = (int)(sr * dur);
        float[] data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / len;
            float time = (float)i / sr;
            float env = Mathf.Exp(-t * 5.5f) * Mathf.Min(1f, i / 120f);
            float s1 = Mathf.Sin(2f * Mathf.PI * f1 * time);
            float s2 = Mathf.Sin(2f * Mathf.PI * f2 * time) * 0.6f;
            float s3 = Mathf.Sin(2f * Mathf.PI * (f2 * 1.5f) * time) * 0.25f;
            data[i] = Mathf.Clamp((s1 + s2 + s3) * env * 0.55f, -1f, 1f);
        }
        var clip = AudioClip.Create("SFX_Chime", len, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
