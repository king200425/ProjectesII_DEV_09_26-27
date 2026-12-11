using System.Collections;
using UnityEngine;

/// <summary>
/// Plays the 3-stage Empowered Attack VFX after a Perfect Dodge:
/// 1. Two rapid random-angle glowing slash lines (2 distinct light shakes + boss flash)
/// 2. 6-frame converging vortex (silent tension + camera micro zoom-in + inward-sucking sparks + breath-hold)
/// 3. 6-frame cross-star explosion (camera zoom punch + heavy shake + hitstop + boss flash + outward sparks)
/// </summary>
[DefaultExecutionOrder(-5)]
[DisallowMultipleComponent]
public sealed class TutorialEmpoweredAttackVFX : MonoBehaviour
{
    [Header("Trigger & Boss Tracking (追踪反击)")]
    public bool triggerOnRightClick = true;
    public bool triggerOnLeftClick = true;
    public KeyCode previewKey = KeyCode.K;
    [Min(1f)] public float autoLockBossRange = 10f;
    [Tooltip("How close to LuBu the player stops after dashing to him.")]
    [Min(0.4f)] public float stopDistanceFromBoss = 1.35f;
    [Min(0.03f)] public float trackDashDuration = 0.10f;
    public Vector2 bossHitOffset = new Vector2(0f, 0.85f);
    public Vector2 forwardFallbackOffset = new Vector2(1.6f, 0.3f);

    [Header("Simple Steel Sword Qi (简洁冷冽剑气 - pixelfx)")]
    public bool useSimpleSwordQi = true;
    public Sprite[] swordQiFrames;
    [Range(12f, 45f)] public float swordQiFps = 28f;
    public Vector2 swordQiScale = new Vector2(1.35f, 1.35f);
    public Vector2 swordQiOffset = new Vector2(0f, 0.1f);
    public float swordQiFirstHitDamage = 20f;
    public float swordQiFirstHitPosture = 15f;
    public float swordQiSecondHitDamage = 35f;
    public float swordQiSecondHitPosture = 30f;

    [Header("Glow Material")]
    public Material glowMaterial;

    [Header("Stage 1: Two Random Slash Lines (前3帧，纤细全屏大斩线)")]
    public Sprite[] slashFrames;
    public Color slashTint = new Color(1f, 0.88f, 1f, 1f);
    public Vector2 slashScale = new Vector2(1.2f, 0.82f);
    [Range(10f, 40f)] public float slashFps = 24f;
    [Min(0.02f)] public float secondSlashDelay = 0.10f;

    [Header("Stage 2: Converging Vortex (中间6帧，无空帧平滑收束)")]
    public Sprite[] vortexFrames;
    public Vector2 vortexScale = new Vector2(2.5f, 2.5f);
    [Range(10f, 40f)] public float vortexFps = 22f;
    [Min(0f)] public float vortexStartDelay = 0.21f;
    [Tooltip("Hold the final peak star frame briefly right before exploding (no blank gap).")]
    [Min(0f)] public float vortexPeakHold = 0.045f;

    [Header("Stage 3: Cross-Star Explosion & Finish (最后6帧，利落压扁爆裂)")]
    public Sprite[] burstFrames;
    public Vector2 burstScale = new Vector2(3.8f, 1.85f);
    [Range(10f, 40f)] public float burstFps = 20f;
    [Range(0, 30)] public int explosionSparkCount = 12;

    [Header("Damage (强化反击伤害与破防)")]
    public float slashDamage = 10f;
    public float slashPostureDamage = 10f;
    public float burstDamage = 35f;
    public float burstPostureDamage = 25f;

    [Header("Camera Shake, Zoom & Hitstop (克制精准的打击感)")]
    [Min(0f)] public float slashShakeDuration = 0.09f;
    [Min(0f)] public float slashShakeStrength = 0.14f;
    [Range(0.92f, 1f)] public float vortexZoomInRatio = 0.965f;
    [Range(1f, 1.06f)] public float burstZoomPunchRatio = 1.015f;
    [Min(0.05f)] public float zoomRecoverDuration = 0.20f;
    [Min(0f)] public float burstShakeDuration = 0.25f;
    [Min(0f)] public float burstShakeStrength = 0.28f;
    [Min(0f)] public float burstHitstopDuration = 0.095f;

    TutorialPlayerDodge dodge;
    Rigidbody2D body;
    SpriteRenderer playerVisual;
    CameraShake cameraShake;
    Camera mainCamera;
    ParticleSystem sparkSystem;

    bool isExecuting;
    bool isTracking;
    bool hasInputFocus = true;
    int claimedInputFrame = -1;
    public bool IsTracking => isTracking;
    public bool ClaimedAttackThisFrame => claimedInputFrame == Time.frameCount;
    bool isZooming;
    float baseOrthoSize = 5f;

    void Awake()
    {
        dodge = GetComponent<TutorialPlayerDodge>();
        body = GetComponent<Rigidbody2D>();
        var move = GetComponent<TutorialPlayerMovement>();
        playerVisual = move != null ? move.playerSprite : GetComponentInChildren<SpriteRenderer>();
        cameraShake = FindFirstObjectByType<CameraShake>();
        mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.orthographic)
            baseOrthoSize = mainCamera.orthographicSize;
    }

    void Update()
    {
        if (!hasInputFocus || Time.timeScale <= 0f || isExecuting) return;

        bool hasBuff = dodge != null && dodge.HasEmpoweredAttack;
        bool triggeredByRight = triggerOnRightClick && hasBuff &&
            dodge.TimeSincePerfectDodge >= 0.22f && Input.GetMouseButtonDown(1);
        bool triggeredByLeft = triggerOnLeftClick && hasBuff && Input.GetMouseButtonDown(0);
        bool triggeredByPreview = previewKey != KeyCode.None && Input.GetKeyDown(previewKey);

        if (triggeredByRight || triggeredByLeft)
        {
            dodge.ConsumeEmpoweredAttack();
            TriggerEmpoweredVFX();
        }
        else if (triggeredByPreview)
        {
            TriggerEmpoweredVFX();
        }
    }

    public void TriggerEmpoweredVFX()
    {
        if (!isActiveAndEnabled || !hasInputFocus || isExecuting) return;
        claimedInputFrame = Time.frameCount;
        if (dodge != null) dodge.CancelDodge();
        StartCoroutine(TrackAndStrikeRoutine());
    }

    IEnumerator TrackAndStrikeRoutine()
    {
        isExecuting = true;
        isTracking = true;
        if (dodge != null) dodge.SetExternalInvincible(true);
        try
        {

            var boss = FindFirstObjectByType<LuBuBossAI>();
            LuBuHealth bossHealth = null;
            SpriteRenderer bossRenderer = null;
            Vector3 impactCenter;

            if (boss != null && Vector2.Distance(transform.position, boss.transform.position) <= autoLockBossRange)
            {
                bossHealth = boss.GetComponent<LuBuHealth>();
                bossRenderer = boss.GetComponent<SpriteRenderer>();

                // Face the boss and dash rapidly right up to him with glowing afterimages.
                float dx = boss.transform.position.x - transform.position.x;
                float sideSign = Mathf.Abs(dx) > 0.05f ? Mathf.Sign(dx) : (playerVisual != null && playerVisual.flipX ? -1f : 1f);
                if (playerVisual != null) playerVisual.flipX = sideSign < 0f;

                Vector3 startPos = transform.position;
                float targetX = boss.transform.position.x - sideSign * stopDistanceFromBoss;
                Vector3 destPos = new Vector3(targetX, startPos.y, startPos.z);

                if (Mathf.Abs(destPos.x - startPos.x) > 0.2f)
                {
                    float elapsed = 0f;
                    int ghostsSpawned = 0;
                    while (elapsed < trackDashDuration)
                    {
                        elapsed += Time.unscaledDeltaTime;
                        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.02f, trackDashDuration));
                        float eased = 1f - (1f - t) * (1f - t);
                        Vector3 nextPos = Vector3.Lerp(startPos, destPos, eased);
                        if (body != null)
                        {
                            body.linearVelocity = Vector2.zero;
                            body.position = nextPos;
                        }
                        transform.position = nextPos;

                        if (dodge != null && ghostsSpawned < 4 && t >= ghostsSpawned * 0.25f)
                        {
                            ghostsSpawned++;
                            Color c = (ghostsSpawned % 2 == 0) ? dodge.empoweredTrailGoldColor : dodge.empoweredTrailColor;
                            dodge.SpawnTrailGhost(c, 0.26f);
                        }
                        yield return null;
                    }
                }

                impactCenter = boss.transform.position + (Vector3)bossHitOffset;
                UnityEngine.Debug.Log("[EmpoweredAttack] 追踪强化反击命中吕布！");
            }
            else
            {
                float facing = playerVisual != null && playerVisual.flipX ? -1f : 1f;
                impactCenter = transform.position + new Vector3(forwardFallbackOffset.x * facing, forwardFallbackOffset.y, 0f);
            }

            if (dodge != null) dodge.SetExternalInvincible(false);
            isTracking = false;
            if (body != null) body.linearVelocity = new Vector2(0f, body.linearVelocity.y);

            if (useSimpleSwordQi && swordQiFrames != null && swordQiFrames.Length > 0)
                yield return StartCoroutine(PlaySimpleSwordQiRoutine(impactCenter, bossHealth, bossRenderer));
            else
                yield return StartCoroutine(PlaySequenceRoutine(impactCenter, bossHealth, bossRenderer));
        }
        finally
        {
            ReleaseCounterControl();
        }
    }

    IEnumerator PlaySimpleSwordQiRoutine(Vector3 center, LuBuHealth bossHealth, SpriteRenderer bossRenderer)
    {
        int order = (playerVisual != null ? playerVisual.sortingOrder : 10) + 6;
        int layerId = playerVisual != null ? playerVisual.sortingLayerID : 0;
        float facing = playerVisual != null && playerVisual.flipX ? -1f : 1f;

        var go = new GameObject("Empowered_SteelSwordQi");
        go.transform.SetPositionAndRotation(center + new Vector3(swordQiOffset.x * facing, swordQiOffset.y, 0f), Quaternion.identity);
        go.transform.localScale = new Vector3(swordQiScale.x * facing, swordQiScale.y, 1f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.color = Color.white;
        sr.sortingLayerID = layerId;
        sr.sortingOrder = order;

        CombatHitFeel.PlaySlashWhoosh();

        float frameStep = 1f / Mathf.Max(1f, swordQiFps);
        for (int i = 0; i < swordQiFrames.Length; i++)
        {
            sr.sprite = swordQiFrames[i];

            // Frame 1: First downward steel slash connects!
            if (i == 1)
            {
                TriggerShake(slashShakeDuration, slashShakeStrength);
                if (bossHealth != null)
                    bossHealth.TakeDamage(swordQiFirstHitDamage, swordQiFirstHitPosture, isHeavy: false, hitPoint: center, hitDirX: facing);
                else if (bossRenderer != null)
                    StartCoroutine(FlashBossRoutine(bossRenderer, Color.white, 0.06f));
            }
            // Frame 4: Crossing return slash connects with heavy punch + hit-stop!
            else if (i == 4)
            {
                TriggerShake(burstShakeDuration, burstShakeStrength * 0.85f);
                if (burstHitstopDuration > 0f)
                    CombatHitFeel.HitStop(burstHitstopDuration);
                if (bossHealth != null)
                    bossHealth.TakeDamage(swordQiSecondHitDamage, swordQiSecondHitPosture, isHeavy: true, hitPoint: center, hitDirX: facing);
                else if (bossRenderer != null)
                    StartCoroutine(FlashBossRoutine(bossRenderer, Color.white, 0.10f));
            }

            yield return new WaitForSecondsRealtime(frameStep);
        }

        Destroy(go);
    }

    IEnumerator PlaySequenceRoutine(Vector3 center, LuBuHealth bossHealth, SpriteRenderer bossRenderer)
    {
        int order = (playerVisual != null ? playerVisual.sortingOrder : 10) + 6;
        int layerId = playerVisual != null ? playerVisual.sortingLayerID : 0;

        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.orthographic && !isZooming)
            baseOrthoSize = mainCamera.orthographicSize;

        // ===== STAGE 1: Two distinct diagonal screen-slicing slashes (2 crisp light shakes) =====
        float sign = Random.value < 0.5f ? 1f : -1f;
        float angle1 = sign * Random.Range(18f, 34f);
        float angle2 = -sign * Random.Range(18f, 38f);

        if (slashFrames != null && slashFrames.Length > 0)
        {
            float hitDir = playerVisual != null && playerVisual.flipX ? -1f : 1f;
            // Slash 1 -> Shake #1 + boss damage & pure-white flash
            StartCoroutine(PlaySpriteBurst(
                "EmpoweredSlash_1", slashFrames, center + new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.12f, 0.12f), 0f),
                slashScale, angle1, slashFps, slashTint, layerId, order));
            TriggerShake(slashShakeDuration, slashShakeStrength);
            if (bossHealth != null) bossHealth.TakeDamage(slashDamage, slashPostureDamage, isHeavy: false, hitPoint: center, hitDirX: hitDir);
            else if (bossRenderer != null) StartCoroutine(FlashBossRoutine(bossRenderer, new Color(1f, 0.72f, 1f, 1f), 0.06f));

            yield return new WaitForSecondsRealtime(secondSlashDelay);

            // Slash 2 -> Shake #2 + boss damage & pure-white flash
            StartCoroutine(PlaySpriteBurst(
                "EmpoweredSlash_2", slashFrames, center + new Vector3(Random.Range(-0.14f, 0.14f), Random.Range(-0.14f, 0.14f), 0f),
                slashScale, angle2, slashFps, slashTint, layerId, order + 1));
            TriggerShake(slashShakeDuration * 1.15f, slashShakeStrength * 1.15f);
            if (bossHealth != null) bossHealth.TakeDamage(slashDamage, slashPostureDamage, isHeavy: false, hitPoint: center, hitDirX: hitDir);
            else if (bossRenderer != null) StartCoroutine(FlashBossRoutine(bossRenderer, Color.white, 0.06f));
        }

        float remainingToVortex = Mathf.Max(0f, vortexStartDelay - secondSlashDelay);
        if (remainingToVortex > 0f)
            yield return new WaitForSecondsRealtime(remainingToVortex);

        // ===== STAGE 2: Converging Vortex (NO shake, gentle smooth zoom-in, hold last frame seamlessly into burst) =====
        if (vortexFrames != null && vortexFrames.Length > 0)
        {
            float vortexDuration = vortexFrames.Length / Mathf.Max(1f, vortexFps) + vortexPeakHold;
            StartCoroutine(ZoomInRoutine(vortexDuration));

            yield return StartCoroutine(PlaySpriteBurst(
                "EmpoweredVortex", vortexFrames, center,
                vortexScale, 0f, vortexFps, Color.white, layerId, order + 1, vortexPeakHold));
        }

        // ===== STAGE 3: Seamless Cross-Star Detonation (Smooth Zoom Punch + Heavy Shake + True Hitstop + Big Damage) =====
        StartCoroutine(ZoomPunchAndRecoverRoutine());
        TriggerShake(burstShakeDuration, burstShakeStrength);
        if (burstHitstopDuration > 0f)
            CombatHitFeel.HitStop(burstHitstopDuration);
        float burstDir = playerVisual != null && playerVisual.flipX ? -1f : 1f;
        if (bossHealth != null)
            bossHealth.TakeDamage(burstDamage, burstPostureDamage, isHeavy: true, hitPoint: center, hitDirX: burstDir);
        else if (bossRenderer != null)
            StartCoroutine(FlashBossRoutine(bossRenderer, new Color(1f, 0.85f, 1f, 1f), 0.11f));
        EmitExplosionSparks(center, layerId, order + 3);

        if (burstFrames != null && burstFrames.Length > 0)
        {
            yield return StartCoroutine(PlaySpriteBurst(
                "EmpoweredBurst", burstFrames, center,
                burstScale, 0f, burstFps, Color.white, layerId, order + 2));
        }
    }

    IEnumerator ZoomInRoutine(float duration)
    {
        if (mainCamera == null || !mainCamera.orthographic) yield break;
        isZooming = true;
        float startSize = mainCamera.orthographicSize;
        float targetSize = baseOrthoSize * vortexZoomInRatio;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.02f, duration));
            float eased = t * t * (3f - 2f * t);
            mainCamera.orthographicSize = Mathf.Lerp(startSize, targetSize, eased);
            yield return null;
        }
        mainCamera.orthographicSize = targetSize;
    }

    IEnumerator ZoomPunchAndRecoverRoutine()
    {
        if (mainCamera == null || !mainCamera.orthographic) yield break;
        isZooming = true;
        float startSize = mainCamera.orthographicSize;
        float punchSize = baseOrthoSize * burstZoomPunchRatio;

        // Smooth quick outward expansion (0.045s) instead of a jarring single-frame jump.
        float punchTime = 0.045f;
        float elapsed = 0f;
        while (elapsed < punchTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / punchTime);
            mainCamera.orthographicSize = Mathf.Lerp(startSize, punchSize, t);
            yield return null;
        }

        elapsed = 0f;
        float dur = Mathf.Max(0.05f, zoomRecoverDuration);
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float eased = 1f - (1f - t) * (1f - t);
            mainCamera.orthographicSize = Mathf.Lerp(punchSize, baseOrthoSize, eased);
            yield return null;
        }

        mainCamera.orthographicSize = baseOrthoSize;
        isZooming = false;
    }

    IEnumerator FlashBossRoutine(SpriteRenderer sr, Color flashColor, float duration)
    {
        if (sr == null) yield break;
        sr.color = flashColor;
        yield return new WaitForSecondsRealtime(duration);
        if (sr != null) sr.color = Color.white;
    }

    IEnumerator PlaySpriteBurst(
        string objName,
        Sprite[] frames,
        Vector3 worldPos,
        Vector2 scale,
        float rotationZ,
        float fps,
        Color tint,
        int sortingLayerID,
        int sortingOrder,
        float holdLastFrame = 0f)
    {
        var go = new GameObject(objName);
        go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, 0f, rotationZ));
        go.transform.localScale = new Vector3(scale.x, scale.y, 1f);

        var sr = go.AddComponent<SpriteRenderer>();
        if (glowMaterial != null) sr.sharedMaterial = glowMaterial;
        sr.color = tint;
        sr.sortingLayerID = sortingLayerID;
        sr.sortingOrder = sortingOrder;

        float frameStep = 1f / Mathf.Max(1f, fps);
        for (int i = 0; i < frames.Length; i++)
        {
            sr.sprite = frames[i];
            yield return new WaitForSecondsRealtime(frameStep);
        }

        if (holdLastFrame > 0f)
            yield return new WaitForSecondsRealtime(holdLastFrame);

        Destroy(go);
    }

    void TriggerShake(float duration, float strength)
    {
        if (cameraShake == null) cameraShake = FindFirstObjectByType<CameraShake>();
        if (cameraShake != null) cameraShake.Shake(duration, strength);
    }

    IEnumerator HitstopRoutine(float duration)
    {
        if (Time.timeScale <= 0.1f) yield break;
        float prev = Time.timeScale;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(duration);
        if (Time.timeScale > 0f)
            Time.timeScale = prev;
    }

    void EnsureSparkSystem(int sortingLayerID, int sortingOrder)
    {
        if (sparkSystem != null) return;
        var go = new GameObject("EmpoweredAttack_Sparks");
        go.transform.SetParent(transform, false);
        sparkSystem = go.AddComponent<ParticleSystem>();
        sparkSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = sparkSystem.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.gravityModifier = 0f;
        main.maxParticles = 200;
        main.startLifetime = 0.35f;
        main.startSpeed = 0f;
        main.startSize = 0.07f;

        var emission = sparkSystem.emission;
        emission.enabled = false;
        var shape = sparkSystem.shape;
        shape.enabled = false;

        var colOverLife = sparkSystem.colorOverLifetime;
        colOverLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) }
        );
        colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

        var r = sparkSystem.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        if (glowMaterial != null) r.sharedMaterial = glowMaterial;
        r.sortingLayerID = sortingLayerID;
        r.sortingOrder = sortingOrder;
    }

    void EmitExplosionSparks(Vector3 center, int sortingLayerID, int sortingOrder)
    {
        if (explosionSparkCount <= 0) return;
        EnsureSparkSystem(sortingLayerID, sortingOrder);
        if (sparkSystem == null) return;

        Color violet = new Color(0.85f, 0.35f, 1f, 1f);
        Color pink = new Color(1f, 0.62f, 0.96f, 1f);
        for (int i = 0; i < explosionSparkCount; i++)
        {
            float rad = Random.Range(0f, Mathf.PI * 2f);
            float spd = Random.Range(2.8f, 7.6f);
            var emit = new ParticleSystem.EmitParams
            {
                position = center + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(-0.15f, 0.15f), 0f),
                velocity = new Vector3(Mathf.Cos(rad) * spd * 1.6f, Mathf.Sin(rad) * spd * 0.65f, 0f),
                startLifetime = Random.Range(0.18f, 0.40f),
                startSize = Random.Range(0.06f, 0.12f),
                startColor = i % 3 == 0 ? Color.white : (i % 2 == 0 ? pink : violet)
            };
            sparkSystem.Emit(emit, 1);
        }
    }

    void ReleaseCounterControl()
    {
        if (isTracking && body != null) body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
        isTracking = false;
        isExecuting = false;
        if (dodge != null) dodge.SetExternalInvincible(false);
    }

    void OnEnable() => hasInputFocus = Application.isFocused;

    void OnApplicationFocus(bool focused)
    {
        hasInputFocus = focused;
        if (!focused) CancelCounter();
    }

    void OnDisable() => CancelCounter();

    void CancelCounter()
    {
        StopAllCoroutines();
        ReleaseCounterControl();
        claimedInputFrame = -1;
        if (isZooming && mainCamera != null && mainCamera.orthographic)
        {
            mainCamera.orthographicSize = baseOrthoSize;
            isZooming = false;
        }
    }
}
