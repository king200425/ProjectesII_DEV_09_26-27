using System.Collections;
using UnityEngine;

/// <summary>
/// Plays the 3-stage Empowered Attack VFX after a Perfect Dodge:
/// 1. Two rapid random-angle glowing slash lines (compressed sleek proportions)
/// 2. 6-frame converging purple-pink vortex (compressed)
/// 3. 6-frame cross-star explosion & dissipation + camera shake + sparks
/// Triggered by Left-Click while TutorialPlayerDodge.HasEmpoweredAttack is true (or Preview Key K).
/// </summary>
[DisallowMultipleComponent]
public sealed class TutorialEmpoweredAttackVFX : MonoBehaviour
{
    [Header("Trigger & Targeting")]
    public KeyCode previewKey = KeyCode.K;
    [Min(0.5f)] public float autoLockBossRange = 5.5f;
    public Vector2 bossHitOffset = new Vector2(0f, 0.85f);
    public Vector2 forwardFallbackOffset = new Vector2(1.6f, 0.3f);

    [Header("Glow Material")]
    public Material glowMaterial;

    [Header("Stage 1: Two Random Slash Lines (前3帧，纤细全屏大斩线)")]
    public Sprite[] slashFrames;
    public Color slashTint = new Color(1f, 0.88f, 1f, 1f);
    public Vector2 slashScale = new Vector2(1.2f, 0.82f);
    [Range(10f, 40f)] public float slashFps = 22f;
    [Min(0.02f)] public float secondSlashDelay = 0.08f;

    [Header("Stage 2: Converging Vortex (中间6帧，保持原比例)")]
    public Sprite[] vortexFrames;
    public Vector2 vortexScale = new Vector2(2.6f, 2.6f);
    [Range(10f, 40f)] public float vortexFps = 20f;
    [Min(0f)] public float vortexStartDelay = 0.15f;

    [Header("Stage 3: Cross-Star Explosion & Finish (最后6帧，超宽压扁爆裂)")]
    public Sprite[] burstFrames;
    public Vector2 burstScale = new Vector2(6.8f, 1.8f);
    [Range(10f, 40f)] public float burstFps = 18f;
    [Range(0, 40)] public int explosionSparkCount = 20;

    [Header("Camera Shake & Hitstop (分层震动与爆裂顿帧)")]
    [Min(0f)] public float slashShakeDuration = 0.06f;
    [Min(0f)] public float slashShakeStrength = 0.06f;
    [Min(0f)] public float burstShakeDuration = 0.24f;
    [Min(0f)] public float burstShakeStrength = 0.24f;
    [Min(0f)] public float burstHitstopDuration = 0.055f;

    TutorialPlayerDodge dodge;
    SpriteRenderer playerVisual;
    CameraShake cameraShake;
    ParticleSystem sparkSystem;

    void Awake()
    {
        dodge = GetComponent<TutorialPlayerDodge>();
        var move = GetComponent<TutorialPlayerMovement>();
        playerVisual = move != null ? move.playerSprite : GetComponentInChildren<SpriteRenderer>();
        cameraShake = FindFirstObjectByType<CameraShake>();
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;

        bool triggeredByEmpoweredClick =
            Input.GetMouseButtonDown(0) && dodge != null && dodge.HasEmpoweredAttack;
        bool triggeredByPreview =
            previewKey != KeyCode.None && Input.GetKeyDown(previewKey);

        if (triggeredByEmpoweredClick)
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
        Vector3 targetPos = ResolveImpactPosition();
        StartCoroutine(PlaySequenceRoutine(targetPos));
    }

    Vector3 ResolveImpactPosition()
    {
        var boss = FindFirstObjectByType<LuBuBossAI>();
        if (boss != null && Vector2.Distance(transform.position, boss.transform.position) <= autoLockBossRange)
            return boss.transform.position + (Vector3)bossHitOffset;

        float facing = playerVisual != null && playerVisual.flipX ? -1f : 1f;
        return transform.position + new Vector3(forwardFallbackOffset.x * facing, forwardFallbackOffset.y, 0f);
    }

    IEnumerator PlaySequenceRoutine(Vector3 center)
    {
        int order = (playerVisual != null ? playerVisual.sortingOrder : 10) + 6;
        int layerId = playerVisual != null ? playerVisual.sortingLayerID : 0;

        // Stage 1: Two rapid dramatic diagonal screen-slicing slashes.
        float sign = Random.value < 0.5f ? 1f : -1f;
        float angle1 = sign * Random.Range(18f, 34f);
        float angle2 = -sign * Random.Range(18f, 38f);

        if (slashFrames != null && slashFrames.Length > 0)
        {
            StartCoroutine(PlaySpriteBurst(
                "EmpoweredSlash_1", slashFrames, center + new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.12f, 0.12f), 0f),
                slashScale, angle1, slashFps, slashTint, layerId, order));
            TriggerShake(slashShakeDuration, slashShakeStrength);

            yield return new WaitForSecondsRealtime(secondSlashDelay);

            StartCoroutine(PlaySpriteBurst(
                "EmpoweredSlash_2", slashFrames, center + new Vector3(Random.Range(-0.14f, 0.14f), Random.Range(-0.14f, 0.14f), 0f),
                slashScale, angle2, slashFps, slashTint, layerId, order + 1));
            TriggerShake(slashShakeDuration, slashShakeStrength);
        }

        float remainingToVortex = Mathf.Max(0f, vortexStartDelay - secondSlashDelay);
        if (remainingToVortex > 0f)
            yield return new WaitForSecondsRealtime(remainingToVortex);

        // Stage 2: 6-frame converging vortex (intentionally no shake for contrast).
        if (vortexFrames != null && vortexFrames.Length > 0)
        {
            yield return StartCoroutine(PlaySpriteBurst(
                "EmpoweredVortex", vortexFrames, center,
                vortexScale, 0f, vortexFps, Color.white, layerId, order + 1));
        }

        // Stage 3: 6-frame cross-star detonation + heavy shake + brief hitstop + sparks.
        TriggerShake(burstShakeDuration, burstShakeStrength);
        if (burstHitstopDuration > 0f)
            StartCoroutine(HitstopRoutine(burstHitstopDuration));
        EmitExplosionSparks(center, layerId, order + 3);

        if (burstFrames != null && burstFrames.Length > 0)
        {
            yield return StartCoroutine(PlaySpriteBurst(
                "EmpoweredBurst", burstFrames, center,
                burstScale, 0f, burstFps, Color.white, layerId, order + 2));
        }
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
        int sortingOrder)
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

    void EmitExplosionSparks(Vector3 center, int sortingLayerID, int sortingOrder)
    {
        if (explosionSparkCount <= 0) return;
        if (sparkSystem == null)
        {
            var go = new GameObject("EmpoweredAttack_Sparks");
            go.transform.SetParent(transform, false);
            sparkSystem = go.AddComponent<ParticleSystem>();
            sparkSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = sparkSystem.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;
            main.gravityModifier = 0.1f;
            main.maxParticles = 120;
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
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var r = sparkSystem.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            if (glowMaterial != null) r.sharedMaterial = glowMaterial;
            r.sortingLayerID = sortingLayerID;
            r.sortingOrder = sortingOrder;
        }

        Color violet = new Color(0.85f, 0.35f, 1f, 1f);
        Color pink = new Color(1f, 0.62f, 0.96f, 1f);
        for (int i = 0; i < explosionSparkCount; i++)
        {
            float rad = Random.Range(0f, Mathf.PI * 2f);
            float spd = Random.Range(2.2f, 6.2f);
            var emit = new ParticleSystem.EmitParams
            {
                position = center + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(-0.15f, 0.15f), 0f),
                velocity = new Vector3(Mathf.Cos(rad) * spd * 1.4f, Mathf.Sin(rad) * spd * 0.7f, 0f),
                startLifetime = Random.Range(0.18f, 0.38f),
                startSize = Random.Range(0.055f, 0.11f),
                startColor = i % 3 == 0 ? Color.white : (i % 2 == 0 ? pink : violet)
            };
            sparkSystem.Emit(emit, 1);
        }
    }
}
