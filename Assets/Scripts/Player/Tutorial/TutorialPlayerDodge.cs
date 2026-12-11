using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Soulslike / NTE (异环) style short-step dodge for TutorialPlayer:
/// - Short backstep / quick-step on Right-Click or Left Shift
/// - Perfect Dodge plays the 8-frame pixel cross-burst VFX + crisp brief slow-mo (no gray screen)
/// - Ends with a luminous cyan-gold trailing afterimage & empowered-attack ready state
/// - Invincible-mode hit flash & light knockback feedback for boss practice
/// </summary>
[DefaultExecutionOrder(10)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D))]
public sealed class TutorialPlayerDodge : MonoBehaviour
{
    [Header("Dodge Feel (短距后撤步)")]
    [Min(.01f)] public float distance = 0.65f;
    [Min(.02f)] public float duration = .13f;
    [Min(0)] public float cooldown = .45f;
    [Min(0)] public float invincibleDuration = .14f;
    [Min(0)] public float inputBufferTime = .12f;
    [Tooltip("Always step opposite to facing direction (holding A faces left -> backsteps right; holding D faces right -> backsteps left).")]
    public bool alwaysBackstep = true;
    public KeyCode alternateKey = KeyCode.LeftShift;

    [Header("Normal Dodge Visuals (玩家拖影)")]
    public bool enableAfterimages = true;
    public Color dodgeTint = new Color(.72f, .95f, 1f, .78f);
    public Color afterimageColor = new Color(.45f, .92f, 1f, .70f);
    [Min(.015f)] public float afterimageInterval = .03f;
    [Min(.05f)] public float afterimageLifetime = .28f;

    [Header("Perfect Dodge Cross VFX (异环风十字架完美闪避特效)")]
    public Sprite[] perfectDodgeVfxFrames;
    public Material perfectDodgeGlowMaterial;
    [Range(8f, 40f)] public float perfectDodgeVfxFps = 20f;
    [Tooltip("Playback speed multiplier for the cross VFX & sparks while slow-mo is active.")]
    [Range(0.1f, 1f)] public float perfectDodgeVfxSlowMultiplier = 0.45f;
    [Tooltip("X = horizontal stretch (longer), Y = vertical squash (flatter).")]
    public Vector2 perfectDodgeVfxScale = new Vector2(2.3f, 0.95f);
    public Vector2 perfectDodgeVfxOffset = new Vector2(0f, 0.2f);
    [Range(0, 40)] public int perfectDodgeSparkCount = 18;
    [Header("Decoupled Slow-Mo (0.1x 骤降→逐步提速→玩家先恢复敌人后恢复)")]
    public bool enablePerfectDodgeSlowMo = true;
    [Range(.05f, 1f)] public float perfectDodgeTimeScale = .10f;
    [Min(0)] public float perfectDodgeSlowDuration = .10f;
    [Min(0.05f)] public float perfectDodgeSlowRecoverDuration = .28f;
    [Range(.05f, 1f)] public float enemyDecoupledSlowScale = .22f;
    [Min(0)] public float enemyExtraSlowDuration = .52f;
    [Min(0.05f)] public float enemySlowRecoverDuration = .25f;

    [Header("Pinned Decoy & Trajectory Streak (原地虚影 + 钉屏位移轨迹)")]
    public Color pinnedDecoyColor = new Color(.55f, .96f, 1f, .92f);
    [Min(0.1f)] public float pinnedDecoyLifetime = .68f;
    [Min(0.1f)] public float pinnedTrajectoryLifetime = .58f;

    [Header("Post-Perfect-Dodge Empowered Trail (闪避结束后强化拖影)")]
    [Tooltip("How long the empowered trail & next-attack buff lasts after a Perfect Dodge.")]
    [Min(0)] public float empoweredDuration = 2.5f;
    public Color empoweredTrailColor = new Color(.35f, .92f, 1f, .82f);
    public Color empoweredTrailGoldColor = new Color(1f, .86f, .28f, .78f);
    [Min(.015f)] public float empoweredTrailInterval = .032f;
    [Min(.05f)] public float empoweredTrailLifetime = .32f;

    [Header("Invincible Hit Feedback (受击反馈)")]
    public Color hitFlashColor = new Color(1f, .22f, .22f, 1f);
    [Min(.02f)] public float hitFlashDuration = .14f;
    [Min(0)] public float hitKnockbackSpeed = 4.2f;
    [Min(0)] public float hitKnockbackDuration = .08f;

    public bool IsDodging => isActiveAndEnabled && remaining > 0;
    public bool IsInvincible => (IsDodging && elapsed < Mathf.Min(invincibleDuration, duration)) || externalInvincible;
    public float CooldownRemaining => Mathf.Max(0, readyAt - Time.time);
    /// <summary>True after a Perfect Dodge until consumed by the next normal attack or timer expires.</summary>
    public bool HasEmpoweredAttack => empoweredRemaining > 0f;
    public float TimeSincePerfectDodge => Time.unscaledTime - lastPerfectDodgeAt;

    public void SetExternalInvincible(bool value) => externalInvincible = value;

    public void SpawnTrailGhost(Color tint, float life)
    {
        if (enableAfterimages) SpawnAfterimage(tint, life);
    }

    public bool ConsumeEmpoweredAttack()
    {
        if (empoweredRemaining <= 0f) return false;
        empoweredRemaining = 0f;
        return true;
    }

    sealed class GhostInstance
    {
        public GameObject go;
        public SpriteRenderer renderer;
        public Color baseColor;
        public float age;
        public float duration;
        public bool active;
    }

    sealed class VfxBurstInstance
    {
        public GameObject go;
        public SpriteRenderer renderer;
        public float age;
        public bool active;
    }

    Rigidbody2D body;
    TutorialPlayerMovement movement;
    TutorialEmpoweredAttackVFX counter;
    bool hasInputFocus = true;
    SpriteRenderer visual;
    ParticleSystem dodgeSparkSystem;
    Color originalSpriteColor = Color.white;

    float remaining, elapsed, readyAt, direction;
    float bufferUntil;
    float afterimageTimer;
    float empoweredRemaining;
    float empoweredTrailTimer;
    int empoweredTrailToggle;
    float lastPerfectDodgeAt = -10f;
    float knockbackRemaining, knockbackDir;
    bool inHitFlash;
    bool externalInvincible;
    Vector3 lastTrailPos;
    Vector3 dodgeStartPos;
    LineRenderer activeTrajectoryLine;
    float trajectoryAge;
    bool trackingTrajectory;

    CollisionDetectionMode2D previousCollisionMode;
    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
    readonly List<GhostInstance> ghostPool = new List<GhostInstance>();
    readonly List<VfxBurstInstance> vfxPool = new List<VfxBurstInstance>();

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        movement = GetComponent<TutorialPlayerMovement>();
        counter = GetComponent<TutorialEmpoweredAttackVFX>();
        visual = movement != null ? movement.playerSprite : GetComponentInChildren<SpriteRenderer>();
        if (visual != null) originalSpriteColor = visual.color;
        lastTrailPos = transform.position;
    }

    void Update()
    {
        if (!hasInputFocus) return;
        float unscaledDt = Time.unscaledDeltaTime;
        bool slowActive = CombatHitFeel.IsInSlowMo;
        float vfxDt = slowActive ? unscaledDt * perfectDodgeVfxSlowMultiplier : unscaledDt;

        UpdateGhosts(unscaledDt);
        UpdatePerfectDodgeVfx(vfxDt);
        UpdatePinnedTrajectory(unscaledDt);

        if (dodgeSparkSystem != null)
        {
            var sparkMain = dodgeSparkSystem.main;
            sparkMain.simulationSpeed = slowActive ? perfectDodgeVfxSlowMultiplier : 1f;
        }

        if (Time.timeScale <= 0f && !slowActive && !CombatHitFeel.IsInHitStop)
        {
            bufferUntil = 0f;
            return;
        }

        bool rightClickReservedForCounter =
            (counter != null && (counter.ClaimedAttackThisFrame || counter.IsTracking)) ||
            HasEmpoweredAttack && TimeSincePerfectDodge >= 0.22f &&
            TryGetComponent<TutorialEmpoweredAttackVFX>(out var empoweredVfx) &&
            empoweredVfx.isActiveAndEnabled && empoweredVfx.triggerOnRightClick;

        if ((!rightClickReservedForCounter && Input.GetMouseButtonDown(1)) ||
            (alternateKey != KeyCode.None && Input.GetKeyDown(alternateKey)))
            bufferUntil = Time.time + inputBufferTime;

        if (!CanControl()) CancelDodge();

        // Spawn crisp pixel silhouette afterimages during the dodge (uses unscaledDt so it stays lush in slow-mo).
        if (IsDodging && enableAfterimages)
        {
            afterimageTimer -= unscaledDt;
            if (afterimageTimer <= 0f)
            {
                afterimageTimer = afterimageInterval;
                Color c = HasEmpoweredAttack ? empoweredTrailColor : afterimageColor;
                SpawnAfterimage(c, afterimageLifetime);
            }
        }

        // Empowered trail after Perfect Dodge (异环闪避结束后的持续拖影).
        if (empoweredRemaining > 0f)
        {
            empoweredRemaining = Mathf.Max(0f, empoweredRemaining - unscaledDt);
            if (!IsDodging && enableAfterimages)
            {
                empoweredTrailTimer -= unscaledDt;
                float moved = Vector3.Distance(transform.position, lastTrailPos);
                if (empoweredTrailTimer <= 0f && moved > 0.02f)
                {
                    empoweredTrailTimer = empoweredTrailInterval;
                    lastTrailPos = transform.position;
                    Color trailCol = (empoweredTrailToggle++ % 2 == 0)
                        ? empoweredTrailColor
                        : empoweredTrailGoldColor;
                    SpawnAfterimage(trailCol, empoweredTrailLifetime);
                }
            }
        }

        // Visual i-frame / empowered tint when not flashing from a hit.
        if (visual != null && !inHitFlash)
        {
            if (IsInvincible)
                visual.color = dodgeTint;
            else if (HasEmpoweredAttack)
                visual.color = Color.Lerp(originalSpriteColor, empoweredTrailColor, 0.25f);
            else
                visual.color = originalSpriteColor;
        }
    }

    bool CanControl() => body != null && body.simulated &&
        movement != null && movement.isActiveAndEnabled &&
        isActiveAndEnabled;

    public bool TryDodge(float horizontal)
    {
        if (!hasInputFocus || (counter != null && (counter.IsTracking || counter.ClaimedAttackThisFrame)) || !CanControl() || (Time.timeScale <= 0f && !CombatHitFeel.IsInSlowMo && !CombatHitFeel.IsInHitStop) || IsDodging || Time.time < readyAt)
            return false;

        bool hasInput = Mathf.Abs(horizontal) > .01f;
        bool lockedToBoss = movement != null && movement.IsFacingBoss;
        if (hasInput && !lockedToBoss && visual != null)
            visual.flipX = horizontal < 0f;

        float facing = visual != null && visual.flipX ? -1f : 1f;
        direction = alwaysBackstep ? -facing : (hasInput ? Mathf.Sign(horizontal) : -facing);

        elapsed = 0f;
        remaining = Mathf.Max(.02f, duration);
        readyAt = Time.time + remaining + Mathf.Max(0f, cooldown);
        afterimageTimer = 0f;
        knockbackRemaining = 0f;
        dodgeStartPos = transform.position;

        previousCollisionMode = body.collisionDetectionMode;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        if (enableAfterimages)
            SpawnAfterimage(afterimageColor, afterimageLifetime);
        return true;
    }

    void FixedUpdate()
    {
        if (!hasInputFocus || (counter != null && counter.IsTracking))
        {
            CancelDodge();
            return;
        }
        if (bufferUntil >= Time.time)
        {
            float inputX = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            if (TryDodge(inputX))
                bufferUntil = 0f;
        }

        if (knockbackRemaining > 0f && !IsDodging)
        {
            knockbackRemaining = Mathf.Max(0f, knockbackRemaining - Time.fixedDeltaTime);
            body.linearVelocity = new Vector2(knockbackDir * hitKnockbackSpeed, body.linearVelocity.y);
            return;
        }

        if (!IsDodging) return;
        if (!CanControl()) { CancelDodge(); return; }

        float dt = Time.fixedDeltaTime;
        float travel = distance / Mathf.Max(.02f, duration) * Mathf.Min(dt, remaining);
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
        body.Cast(Vector2.right * direction, filter, hits, travel + .015f);
        foreach (var hit in hits)
        {
            if (hit.collider == null || hit.collider.attachedRigidbody == body ||
                hit.normal.x * direction > -.5f) continue;
            travel = Mathf.Min(travel, Mathf.Max(0f, hit.distance - .015f));
        }

        body.linearVelocity = new Vector2(direction * travel / dt, body.linearVelocity.y);
        remaining = Mathf.Max(0f, remaining - dt);
        elapsed += dt;

        if (remaining <= 0f)
        {
            body.collisionDetectionMode = previousCollisionMode;
            if (HasEmpoweredAttack && enableAfterimages)
                SpawnAfterimage(empoweredTrailGoldColor, empoweredTrailLifetime * 1.25f);
            if (visual != null && !inHitFlash)
                visual.color = HasEmpoweredAttack ? Color.Lerp(originalSpriteColor, empoweredTrailColor, 0.25f) : originalSpriteColor;
        }
    }

    /// <summary>Called when an enemy attack overlaps the player during dodge i-frames.</summary>
    public void OnPerfectDodge(string attackLabel)
    {
        if (Time.unscaledTime - lastPerfectDodgeAt < 0.22f) return;
        lastPerfectDodgeAt = Time.unscaledTime;

        // 1. Layer 5: Fire 3-layer Perfect Dodge SFX at the exact moment time drops to 0.1x!
        CombatHitFeel.PlayPerfectDodgeChime();

        // 2. Layers 1-3: Decoupled slow-mo (0.1x snap -> player ramps up first -> boss stays slowed longer!).
        if (enablePerfectDodgeSlowMo)
        {
            CombatHitFeel.DecoupledPerfectDodgeSlowMo(
                perfectDodgeTimeScale,
                perfectDodgeSlowDuration,
                perfectDodgeSlowRecoverDuration,
                enemyDecoupledSlowScale,
                enemyExtraSlowDuration,
                enemySlowRecoverDuration);
        }

        // 3. Layer 4: Pin glowing decoy silhouette at the dodge spot + nail displacement trajectory into screen!
        SpawnPinnedDecoy();
        StartPinnedTrajectory(dodgeStartPos, transform.position);

        // 4. Spawn the 8-frame glowing pixel cross-burst VFX + crisp spark burst.
        SpawnPerfectDodgeVfx();
        EmitPerfectDodgeSparks();

        // 5. Activate empowered post-dodge trail (ready for tracking counter-attack).
        empoweredRemaining = empoweredDuration;
        empoweredTrailTimer = 0f;
        lastTrailPos = transform.position;
    }

    void SpawnPinnedDecoy()
    {
        if (!enableAfterimages || visual == null || visual.sprite == null) return;
        // Leave a luminous glowing silhouette pinned right where the blade missed!
        var go = new GameObject("PerfectDodge_PinnedDecoy");
        go.transform.SetPositionAndRotation(visual.transform.position, visual.transform.rotation);
        go.transform.localScale = visual.transform.lossyScale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = visual.sprite;
        sr.flipX = visual.flipX;
        sr.flipY = visual.flipY;
        if (perfectDodgeGlowMaterial != null) sr.sharedMaterial = perfectDodgeGlowMaterial;
        sr.color = pinnedDecoyColor;
        sr.sortingLayerID = visual.sortingLayerID;
        sr.sortingOrder = visual.sortingOrder - 1;

        var ghost = new GhostInstance
        {
            go = go,
            renderer = sr,
            baseColor = pinnedDecoyColor,
            age = 0f,
            duration = pinnedDecoyLifetime,
            active = true
        };
        ghostPool.Add(ghost);
    }

    void StartPinnedTrajectory(Vector3 startWorld, Vector3 currentWorld)
    {
        if (activeTrajectoryLine == null)
        {
            var go = new GameObject("PerfectDodge_Trajectory");
            activeTrajectoryLine = go.AddComponent<LineRenderer>();
            activeTrajectoryLine.useWorldSpace = true;
            activeTrajectoryLine.positionCount = 2;
            activeTrajectoryLine.numCapVertices = 2;
            activeTrajectoryLine.material = perfectDodgeGlowMaterial != null
                ? perfectDodgeGlowMaterial
                : new Material(Shader.Find("Sprites/Default"));
            activeTrajectoryLine.sortingLayerID = visual != null ? visual.sortingLayerID : 0;
            activeTrajectoryLine.sortingOrder = (visual != null ? visual.sortingOrder : 10) + 2;
        }

        Vector3 offset = new Vector3(0f, 0.2f, 0f);
        activeTrajectoryLine.enabled = true;
        activeTrajectoryLine.SetPosition(0, startWorld + offset);
        activeTrajectoryLine.SetPosition(1, currentWorld + offset);
        activeTrajectoryLine.startWidth = 0.08f;
        activeTrajectoryLine.endWidth = 0.22f;
        activeTrajectoryLine.startColor = new Color(0.45f, 0.92f, 1f, 0.95f);
        activeTrajectoryLine.endColor = new Color(1f, 0.96f, 0.85f, 1f);
        trajectoryAge = 0f;
        trackingTrajectory = true;
    }

    void UpdatePinnedTrajectory(float unscaledDt)
    {
        if (activeTrajectoryLine == null || !activeTrajectoryLine.enabled) return;

        // Keep extending the endpoint until the dodge step finishes, then nail it in place!
        if (trackingTrajectory)
        {
            activeTrajectoryLine.SetPosition(1, transform.position + new Vector3(0f, 0.2f, 0f));
            if (!IsDodging) trackingTrajectory = false;
        }

        trajectoryAge += unscaledDt;
        float t = Mathf.Clamp01(trajectoryAge / Mathf.Max(0.05f, pinnedTrajectoryLifetime));
        float alpha = (1f - t) * (1f - t);
        activeTrajectoryLine.startColor = new Color(0.45f, 0.92f, 1f, 0.95f * alpha);
        activeTrajectoryLine.endColor = new Color(1f, 0.96f, 0.85f, alpha);
        activeTrajectoryLine.startWidth = 0.08f * (1f - t * 0.6f);
        activeTrajectoryLine.endWidth = 0.22f * (1f - t * 0.7f);

        if (t >= 1f)
            activeTrajectoryLine.enabled = false;
    }

    /// <summary>Called when an attack hits the player while invincible (tutorial practice feedback).</summary>
    public void OnInvincibleHit(Vector2 attackerPosition, string attackLabel)
    {
        UnityEngine.Debug.Log($"[LuBu] {attackLabel}命中玩家（无敌测试中，未扣血）");

        if (hitKnockbackDuration > 0f && hitKnockbackSpeed > 0f)
        {
            float dx = transform.position.x - attackerPosition.x;
            knockbackDir = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : (visual != null && visual.flipX ? 1f : -1f);
            knockbackRemaining = hitKnockbackDuration;
        }

        if (visual != null && isActiveAndEnabled)
            StartCoroutine(HitFlashRoutine());
    }

    void SpawnPerfectDodgeVfx()
    {
        if (perfectDodgeVfxFrames == null || perfectDodgeVfxFrames.Length == 0) return;

        VfxBurstInstance inst = null;
        for (int i = 0; i < vfxPool.Count; i++)
        {
            if (!vfxPool[i].active) { inst = vfxPool[i]; break; }
        }

        if (inst == null)
        {
            var go = new GameObject("PerfectDodge_CrossVFX");
            var sr = go.AddComponent<SpriteRenderer>();
            if (perfectDodgeGlowMaterial != null)
                sr.sharedMaterial = perfectDodgeGlowMaterial;
            sr.sortingLayerID = visual != null ? visual.sortingLayerID : 0;
            sr.sortingOrder = (visual != null ? visual.sortingOrder : 10) + 5;
            inst = new VfxBurstInstance { go = go, renderer = sr };
            vfxPool.Add(inst);
        }

        Vector3 spawnPos = transform.position + (Vector3)perfectDodgeVfxOffset;
        inst.go.transform.SetPositionAndRotation(spawnPos, Quaternion.identity);
        inst.go.transform.localScale = new Vector3(perfectDodgeVfxScale.x, perfectDodgeVfxScale.y, 1f);
        inst.renderer.flipX = visual != null && visual.flipX;
        inst.renderer.sprite = perfectDodgeVfxFrames[0];
        inst.renderer.color = Color.white;
        inst.age = 0f;
        inst.active = true;
        inst.go.SetActive(true);
    }

    void EnsureDodgeSparkSystem()
    {
        if (dodgeSparkSystem != null) return;
        var go = new GameObject("PerfectDodge_Sparks");
        go.transform.SetParent(transform, false);
        dodgeSparkSystem = go.AddComponent<ParticleSystem>();
        dodgeSparkSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = dodgeSparkSystem.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.gravityModifier = 0.15f;
        main.maxParticles = 120;
        main.startLifetime = 0.3f;
        main.startSpeed = 0f;
        main.startSize = 0.06f;

        var emission = dodgeSparkSystem.emission;
        emission.enabled = false;
        var shape = dodgeSparkSystem.shape;
        shape.enabled = false;

        var colOverLife = dodgeSparkSystem.colorOverLifetime;
        colOverLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) }
        );
        colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeOverLife = dodgeSparkSystem.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));

        var r = dodgeSparkSystem.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        if (perfectDodgeGlowMaterial != null)
            r.sharedMaterial = perfectDodgeGlowMaterial;
        r.sortingLayerID = visual != null ? visual.sortingLayerID : 0;
        r.sortingOrder = (visual != null ? visual.sortingOrder : 10) + 6;
    }

    void EmitPerfectDodgeSparks()
    {
        if (perfectDodgeSparkCount <= 0) return;
        EnsureDodgeSparkSystem();
        if (dodgeSparkSystem == null) return;

        Vector3 origin = transform.position + (Vector3)perfectDodgeVfxOffset;
        for (int i = 0; i < perfectDodgeSparkCount; i++)
        {
            float side = (i % 2 == 0) ? 1f : -1f;
            float roll = Random.value;
            Color c = roll < 0.45f ? empoweredTrailColor : roll < 0.8f ? empoweredTrailGoldColor : Color.white;
            var emit = new ParticleSystem.EmitParams
            {
                position = origin + new Vector3(side * Random.Range(0.05f, 0.45f), Random.Range(-0.18f, 0.18f), 0f),
                velocity = new Vector3(side * Random.Range(2.2f, 6.2f), Random.Range(-1.1f, 1.4f), 0f),
                startLifetime = Random.Range(0.18f, 0.38f),
                startSize = Random.Range(0.055f, 0.11f),
                startColor = c
            };
            dodgeSparkSystem.Emit(emit, 1);
        }
    }

    void UpdatePerfectDodgeVfx(float dt)
    {
        if (perfectDodgeVfxFrames == null || perfectDodgeVfxFrames.Length == 0) return;
        float fps = Mathf.Max(1f, perfectDodgeVfxFps);

        for (int i = 0; i < vfxPool.Count; i++)
        {
            VfxBurstInstance inst = vfxPool[i];
            if (!inst.active) continue;
            inst.age += dt;
            int frame = Mathf.FloorToInt(inst.age * fps);
            if (frame >= perfectDodgeVfxFrames.Length)
            {
                inst.active = false;
                inst.go.SetActive(false);
            }
            else
            {
                inst.renderer.sprite = perfectDodgeVfxFrames[frame];
            }
        }
    }

    IEnumerator HitFlashRoutine()
    {
        inHitFlash = true;
        if (visual != null) visual.color = hitFlashColor;
        yield return new WaitForSeconds(hitFlashDuration);
        inHitFlash = false;
        if (visual != null)
            visual.color = IsInvincible ? dodgeTint : originalSpriteColor;
    }

    void UpdateGhosts(float dt)
    {
        for (int i = 0; i < ghostPool.Count; i++)
        {
            GhostInstance g = ghostPool[i];
            if (!g.active) continue;
            g.age += dt;
            float t = Mathf.Clamp01(g.age / Mathf.Max(.01f, g.duration));
            Color c = g.baseColor;
            c.a = g.baseColor.a * (1f - t) * (1f - t);
            g.renderer.color = c;
            if (g.age >= g.duration)
            {
                g.active = false;
                g.go.SetActive(false);
            }
        }
    }

    void SpawnAfterimage(Color tint, float life)
    {
        if (visual == null || visual.sprite == null) return;

        GhostInstance inst = null;
        for (int i = 0; i < ghostPool.Count; i++)
        {
            if (!ghostPool[i].active) { inst = ghostPool[i]; break; }
        }

        if (inst == null)
        {
            var go = new GameObject("PlayerDodge_Afterimage");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerID = visual.sortingLayerID;
            sr.sortingOrder = visual.sortingOrder - 1;
            inst = new GhostInstance { go = go, renderer = sr };
            ghostPool.Add(inst);
        }

        inst.go.transform.SetPositionAndRotation(visual.transform.position, visual.transform.rotation);
        inst.go.transform.localScale = visual.transform.lossyScale;
        inst.renderer.sprite = visual.sprite;
        inst.renderer.flipX = visual.flipX;
        inst.renderer.flipY = visual.flipY;
        inst.renderer.color = tint;
        inst.baseColor = tint;
        inst.age = 0f;
        inst.duration = life;
        inst.active = true;
        inst.go.SetActive(true);
    }

    public void CancelDodge()
    {
        if (remaining > 0f && body != null)
        {
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
            body.collisionDetectionMode = previousCollisionMode;
        }
        remaining = 0f;
        knockbackRemaining = 0f;
        elapsed = 0f;
        bufferUntil = 0f;
        if (visual != null && !inHitFlash) visual.color = originalSpriteColor;
    }

    void OnEnable() => hasInputFocus = Application.isFocused;

    void OnApplicationFocus(bool focused)
    {
        hasInputFocus = focused;
        if (!focused) CancelDodge();
    }

    void OnDisable()
    {
        externalInvincible = false;
        CancelDodge();
        empoweredRemaining = 0f;
        inHitFlash = false;
    }

    void OnDestroy()
    {
        for (int i = 0; i < ghostPool.Count; i++)
            if (ghostPool[i].go != null) Destroy(ghostPool[i].go);
        for (int i = 0; i < vfxPool.Count; i++)
            if (vfxPool[i].go != null) Destroy(vfxPool[i].go);
        if (activeTrajectoryLine != null) Destroy(activeTrajectoryLine.gameObject);
    }
}
