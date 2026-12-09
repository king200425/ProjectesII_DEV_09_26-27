using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Basic melee katana attack for TutorialPlayer:
/// - Starting from Idle, 1st swing slices UPWARD; continuous clicks alternate UP -> DOWN -> UP
/// - If you stop after a single swing, the blade pauses briefly at the top then slowly lowers back to guard
/// - All 4 pixel slash arcs are orientation-normalized to always sweep forward matching the swing direction
/// </summary>
[DisallowMultipleComponent]
public sealed class TutorialPlayerAttack : MonoBehaviour
{
    enum BladePhase
    {
        Idle,
        Swinging,
        HoldAfterSwing,
        ReturningToIdle
    }

    [Header("Weapon Visual (初始佩刀)")]
    public Sprite katanaSprite;
    public Vector2 handLocalOffset = new Vector2(0.18f, -0.05f);
    public Vector2 katanaScale = new Vector2(1.45f, 1.45f);
    public float idleGuardAngle = -32f;
    public float upSwingEndAngle = 88f;
    public float downSwingEndAngle = -78f;

    [Header("Random Slash Arcs (随机刀光)")]
    public Sprite[] slashArcSprites;
    public Material slashGlowMaterial;
    public Color slashColor = new Color(0.86f, 0.96f, 1f, 0.95f);
    public Vector2 slashOffset = new Vector2(0.95f, 0.14f);
    public Vector2 slashScale = new Vector2(1.65f, 1.45f);
    [Min(0.05f)] public float slashLifetime = 0.18f;
    [Range(0f, 20f)] public float randomAngleJitter = 10f;

    [Header("Swing Rhythm (挥刀速度与收刀节奏)")]
    [Min(0.08f)] public float swingDuration = 0.22f;
    [Tooltip("Minimum time between attacks when chaining UP -> DOWN.")]
    [Min(0.08f)] public float attackCooldown = 0.28f;
    [Tooltip("Brief pause at the end of a swing to wait for a combo follow-up.")]
    [Min(0.04f)] public float holdAfterSwingDuration = 0.18f;
    [Tooltip("Slow, graceful lowering speed back to idle guard when only swinging once.")]
    [Min(0.1f)] public float returnToIdleDuration = 0.42f;
    [Min(0f)] public float inputBufferTime = 0.16f;

    [Header("Hitbox & Feedback")]
    public Vector2 hitBoxOffset = new Vector2(1.05f, 0.15f);
    public Vector2 hitBoxSize = new Vector2(1.7f, 1.35f);
    public int attackDamage = 10;
    [Min(0f)] public float hitShakeDuration = 0.05f;
    [Min(0f)] public float hitShakeStrength = 0.045f;

    TutorialPlayerDodge dodge;
    SpriteRenderer playerVisual;
    CameraShake cameraShake;

    Transform katanaPivot;
    SpriteRenderer katanaRenderer;

    BladePhase bladePhase = BladePhase.Idle;
    float currentAngle;
    float phaseStartAngle;
    float phaseTargetAngle;
    float phaseElapsed;

    float nextAttackAt;
    float bufferUntil;
    bool nextSwingIsUp = true;
    int lastArcIndex = -1;
    int comboCounter;

    readonly HashSet<Component> hitTargets = new HashSet<Component>();

    void Awake()
    {
        dodge = GetComponent<TutorialPlayerDodge>();
        var move = GetComponent<TutorialPlayerMovement>();
        playerVisual = move != null ? move.playerSprite : GetComponentInChildren<SpriteRenderer>();
        cameraShake = FindFirstObjectByType<CameraShake>();
        currentAngle = idleGuardAngle;
        SetupKatanaVisual();
    }

    void SetupKatanaVisual()
    {
        Transform existing = transform.Find("KatanaPivot");
        if (existing != null)
        {
            katanaPivot = existing;
            katanaRenderer = existing.GetComponentInChildren<SpriteRenderer>();
        }
        else
        {
            var pivotObj = new GameObject("KatanaPivot");
            pivotObj.transform.SetParent(transform, false);
            katanaPivot = pivotObj.transform;

            var bladeObj = new GameObject("KatanaBlade");
            bladeObj.transform.SetParent(katanaPivot, false);
            bladeObj.transform.localPosition = Vector3.zero;
            katanaRenderer = bladeObj.AddComponent<SpriteRenderer>();
        }

        if (katanaRenderer != null)
        {
            if (katanaSprite != null) katanaRenderer.sprite = katanaSprite;
            katanaRenderer.transform.localScale = new Vector3(katanaScale.x, katanaScale.y, 1f);
            if (playerVisual != null)
            {
                katanaRenderer.sortingLayerID = playerVisual.sortingLayerID;
                katanaRenderer.sortingOrder = playerVisual.sortingOrder + 1;
            }
        }
    }

    void Update()
    {
        if (Time.timeScale <= 0f)
        {
            bufferUntil = 0f;
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            if (dodge != null && dodge.HasEmpoweredAttack)
            {
                StartBladeSwing(upward: true);
                nextAttackAt = Time.time + attackCooldown;
                bufferUntil = 0f;
                UpdateKatanaTransform();
                return;
            }
            bufferUntil = Time.time + inputBufferTime;
        }

        if (bufferUntil >= Time.time && Time.time >= nextAttackAt && (dodge == null || !dodge.IsDodging))
        {
            bufferUntil = 0f;
            PerformNormalAttack();
        }

        UpdateKatanaTransform();
    }

    void UpdateKatanaTransform()
    {
        if (katanaPivot == null) return;

        bool facingLeft = playerVisual != null && playerVisual.flipX;
        float sign = facingLeft ? -1f : 1f;

        katanaPivot.localPosition = new Vector3(handLocalOffset.x * sign, handLocalOffset.y, 0f);
        katanaPivot.localScale = new Vector3(sign, 1f, 1f);

        float dt = Time.deltaTime;
        switch (bladePhase)
        {
            case BladePhase.Idle:
                currentAngle = idleGuardAngle + Mathf.Sin(Time.time * 3.5f) * 2.5f;
                nextSwingIsUp = true; // First swing from idle always goes UP.
                break;

            case BladePhase.Swinging:
                phaseElapsed += dt;
                float t = Mathf.Clamp01(phaseElapsed / Mathf.Max(0.05f, swingDuration));
                // Smooth ease-out curve for weighty, readable katana arc.
                float eased = 1f - Mathf.Pow(1f - t, 2.4f);
                currentAngle = Mathf.Lerp(phaseStartAngle, phaseTargetAngle, eased);
                if (t >= 1f)
                {
                    bladePhase = BladePhase.HoldAfterSwing;
                    phaseElapsed = 0f;
                }
                break;

            case BladePhase.HoldAfterSwing:
                phaseElapsed += dt;
                currentAngle = phaseTargetAngle;
                if (phaseElapsed >= holdAfterSwingDuration)
                {
                    bladePhase = BladePhase.ReturningToIdle;
                    phaseStartAngle = currentAngle;
                    phaseTargetAngle = idleGuardAngle;
                    phaseElapsed = 0f;
                }
                break;

            case BladePhase.ReturningToIdle:
                phaseElapsed += dt;
                float rt = Mathf.Clamp01(phaseElapsed / Mathf.Max(0.08f, returnToIdleDuration));
                // Smooth slow lowering back to guard pose.
                float smooth = rt * rt * (3f - 2f * rt);
                currentAngle = Mathf.Lerp(phaseStartAngle, idleGuardAngle, smooth);
                if (rt >= 1f)
                {
                    bladePhase = BladePhase.Idle;
                    nextSwingIsUp = true;
                }
                break;
        }

        katanaPivot.localRotation = Quaternion.Euler(0f, 0f, currentAngle);
    }

    void StartBladeSwing(bool upward)
    {
        if (bladePhase == BladePhase.Idle || bladePhase == BladePhase.ReturningToIdle)
        {
            phaseStartAngle = upward ? Mathf.Min(currentAngle, -52f) : Mathf.Max(currentAngle, 72f);
        }
        else
        {
            phaseStartAngle = currentAngle;
        }

        phaseTargetAngle = upward ? upSwingEndAngle : downSwingEndAngle;
        phaseElapsed = 0f;
        bladePhase = BladePhase.Swinging;
    }

    void PerformNormalAttack()
    {
        // If chaining during swing/hold, alternate UP -> DOWN -> UP; from idle/return, start with UP.
        bool upward = (bladePhase == BladePhase.Idle || bladePhase == BladePhase.ReturningToIdle)
            ? true
            : nextSwingIsUp;

        nextSwingIsUp = !upward;
        nextAttackAt = Time.time + attackCooldown;
        comboCounter = (comboCounter % 3) + 1;

        StartBladeSwing(upward);
        SpawnRandomSlashArc(upward);
        CheckMeleeHits();
    }

    void SpawnRandomSlashArc(bool upward)
    {
        if (slashArcSprites == null || slashArcSprites.Length == 0) return;

        int idx = Random.Range(0, slashArcSprites.Length);
        if (slashArcSprites.Length > 1 && idx == lastArcIndex)
            idx = (idx + 1) % slashArcSprites.Length;
        lastArcIndex = idx;

        bool facingLeft = playerVisual != null && playerVisual.flipX;
        float sign = facingLeft ? -1f : 1f;

        // Normalize each of the 4 raw slash sprites so they ALWAYS curve forward in facing direction
        // and sweep upward on UP-swings or downward on DOWN-swings.
        float baseAngle = 0f;
        float baseFlipX = 1f;
        float baseFlipY = 1f;

        switch (idx)
        {
            case 0: // Raw image bulges LEFT "(" -> flipX to bulge RIGHT ")"
                baseFlipX = -1f;
                baseFlipY = upward ? 1f : -1f;
                baseAngle = upward ? 10f : -10f;
                break;
            case 1: // Raw image is a TOP arch -> rotate forward-down or flipY for forward-up
                baseFlipX = 1f;
                baseFlipY = upward ? -1f : 1f;
                baseAngle = upward ? 28f : -28f;
                break;
            case 2: // Raw image bulges RIGHT-UP (natural downward slash)
                baseFlipX = 1f;
                baseFlipY = upward ? -1f : 1f;
                baseAngle = upward ? 8f : -8f;
                break;
            case 3: // Raw image bulges RIGHT-DOWN (natural upward slash)
                baseFlipX = 1f;
                baseFlipY = upward ? 1f : -1f;
                baseAngle = upward ? 8f : -8f;
                break;
        }

        float jitter = Random.Range(-randomAngleJitter, randomAngleJitter);
        float finalAngle = (baseAngle + jitter) * sign;

        Vector3 spawnPos = transform.position + new Vector3(slashOffset.x * sign, slashOffset.y, 0f);
        var go = new GameObject("PlayerSlashArc");
        go.transform.SetPositionAndRotation(spawnPos, Quaternion.Euler(0f, 0f, finalAngle));
        go.transform.localScale = new Vector3(
            slashScale.x * sign * baseFlipX,
            slashScale.y * baseFlipY,
            1f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = slashArcSprites[idx];
        sr.color = slashColor;
        if (slashGlowMaterial != null) sr.sharedMaterial = slashGlowMaterial;
        if (playerVisual != null)
        {
            sr.sortingLayerID = playerVisual.sortingLayerID;
            sr.sortingOrder = playerVisual.sortingOrder + 3;
        }

        StartCoroutine(FadeSlashRoutine(go, sr));
    }

    IEnumerator FadeSlashRoutine(GameObject go, SpriteRenderer sr)
    {
        float age = 0f;
        Vector3 startScale = go.transform.localScale;
        Vector3 endScale = startScale * 1.12f;
        Color startColor = sr.color;

        while (age < slashLifetime)
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / Mathf.Max(0.01f, slashLifetime));
            go.transform.localScale = Vector3.Lerp(startScale, endScale, t);
            Color c = startColor;
            c.a = startColor.a * (1f - t * t);
            sr.color = c;
            yield return null;
        }

        Destroy(go);
    }

    void CheckMeleeHits()
    {
        bool facingLeft = playerVisual != null && playerVisual.flipX;
        float sign = facingLeft ? -1f : 1f;
        Vector2 center = (Vector2)transform.position + new Vector2(hitBoxOffset.x * sign, hitBoxOffset.y);

        Collider2D[] cols = Physics2D.OverlapBoxAll(center, hitBoxSize, 0f);
        hitTargets.Clear();
        bool landedAnyHit = false;

        foreach (Collider2D col in cols)
        {
            if (col == null || col.transform.IsChildOf(transform)) continue;

            var lubu = col.GetComponentInParent<LuBuBossAI>();
            if (lubu != null && hitTargets.Add(lubu))
            {
                landedAnyHit = true;
                UnityEngine.Debug.Log($"[PlayerAttack] 第 {comboCounter} 刀普通斩击命中吕布！(预计伤害: {attackDamage})");
                var bossSr = lubu.GetComponent<SpriteRenderer>();
                if (bossSr != null) StartCoroutine(FlashTargetRoutine(bossSr));
                continue;
            }

            var bossHitbox = col.GetComponentInParent<BossBodyHitbox>();
            if (bossHitbox != null && hitTargets.Add(bossHitbox))
            {
                landedAnyHit = true;
                bossHitbox.TakeDamage(attackDamage);
                continue;
            }

            var enemy = col.GetComponentInParent<EnemyHealth>();
            if (enemy != null && hitTargets.Add(enemy))
            {
                landedAnyHit = true;
                enemy.TakeDamage(attackDamage);
            }
        }

        if (landedAnyHit)
        {
            if (cameraShake == null) cameraShake = FindFirstObjectByType<CameraShake>();
            if (cameraShake != null) cameraShake.Shake(hitShakeDuration, hitShakeStrength);
        }
    }

    IEnumerator FlashTargetRoutine(SpriteRenderer targetSr)
    {
        if (targetSr == null) yield break;
        Color prev = targetSr.color;
        targetSr.color = new Color(1f, 0.55f, 0.55f, 1f);
        yield return new WaitForSeconds(0.07f);
        if (targetSr != null) targetSr.color = prev;
    }

    void OnDrawGizmosSelected()
    {
        float sign = playerVisual != null && playerVisual.flipX ? -1f : 1f;
        Vector3 center = transform.position + new Vector3(hitBoxOffset.x * sign, hitBoxOffset.y, 0f);
        Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.65f);
        Gizmos.DrawWireCube(center, hitBoxSize);
    }
}
