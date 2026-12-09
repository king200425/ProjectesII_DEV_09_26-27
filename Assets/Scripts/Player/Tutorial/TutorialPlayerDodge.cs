using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Soulslike / Phantom Blade Zero style dodge for TutorialPlayer:
/// - Right-click or Left Shift horizontal ghost-step with input buffering
/// - Cyan-white pixel silhouette afterimages & i-frame visual cue
/// - Perfect-dodge brief slow-motion & flash feedback
/// - Invincible-mode hit flash & light knockback feedback for boss practice
/// </summary>
[DefaultExecutionOrder(10)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D))]
public sealed class TutorialPlayerDodge : MonoBehaviour
{
    [Header("Dodge Feel (短距后撤步 / 垫步)")]
    [Min(.01f)] public float distance = 1.0f;
    [Min(.02f)] public float duration = .14f;
    [Min(0)] public float cooldown = .45f;
    [Min(0)] public float invincibleDuration = .14f;
    [Min(0)] public float inputBufferTime = .12f;
    [Tooltip("When no A/D key is held, step backward (opposite to facing) instead of forward.")]
    public bool neutralBackstep = true;
    public KeyCode alternateKey = KeyCode.LeftShift;

    [Header("Dodge Visuals (残影)")]
    public bool enableAfterimages = true;
    public Color dodgeTint = new Color(.72f, .95f, 1f, .78f);
    public Color afterimageColor = new Color(.45f, .90f, 1f, .55f);
    [Min(.02f)] public float afterimageInterval = .055f;
    [Min(.05f)] public float afterimageLifetime = .16f;

    [Header("Perfect Dodge Feedback (异环风完美闪避减速领域)")]
    public bool enablePerfectDodgeSlowMo = true;
    [Range(.05f, 1f)] public float perfectDodgeTimeScale = .22f;
    [Min(0)] public float perfectDodgeSlowDuration = 1.5f;
    public Color perfectDodgeFlashColor = new Color(.55f, 1f, .95f, 1f);

    [Header("Invincible Hit Feedback (受击反馈)")]
    public Color hitFlashColor = new Color(1f, .22f, .22f, 1f);
    [Min(.02f)] public float hitFlashDuration = .14f;
    [Min(0)] public float hitKnockbackSpeed = 4.2f;
    [Min(0)] public float hitKnockbackDuration = .08f;

    public bool IsDodging => isActiveAndEnabled && remaining > 0;
    public bool IsInvincible => IsDodging && elapsed < Mathf.Min(invincibleDuration, duration);
    public float CooldownRemaining => Mathf.Max(0, readyAt - Time.time);

    sealed class GhostInstance
    {
        public GameObject go;
        public SpriteRenderer renderer;
        public Color baseColor;
        public float age;
        public float duration;
        public bool active;
    }

    Rigidbody2D body;
    TutorialPlayerMovement movement;
    SpriteRenderer visual;
    Color originalSpriteColor = Color.white;

    float remaining, elapsed, readyAt, direction;
    float bufferUntil;
    float afterimageTimer;
    float lastPerfectDodgeAt = -10f;
    float knockbackRemaining, knockbackDir;
    bool inSlowMo;
    bool inHitFlash;

    CollisionDetectionMode2D previousCollisionMode;
    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
    readonly List<GhostInstance> ghostPool = new List<GhostInstance>();

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        movement = GetComponent<TutorialPlayerMovement>();
        visual = movement != null ? movement.playerSprite : GetComponentInChildren<SpriteRenderer>();
        if (visual != null) originalSpriteColor = visual.color;
    }

    void Update()
    {
        UpdateGhosts(Time.unscaledDeltaTime);

        if (Time.timeScale <= 0f && !inSlowMo)
        {
            bufferUntil = 0f;
            return;
        }

        if (Input.GetMouseButtonDown(1) || (alternateKey != KeyCode.None && Input.GetKeyDown(alternateKey)))
            bufferUntil = Time.time + inputBufferTime;

        if (!CanControl()) CancelDodge();

        // Spawn pixel silhouette afterimages during the dodge.
        if (IsDodging && enableAfterimages)
        {
            afterimageTimer -= Time.deltaTime;
            if (afterimageTimer <= 0f)
            {
                afterimageTimer = afterimageInterval;
                SpawnAfterimage(afterimageColor, afterimageLifetime);
            }
        }

        // Visual i-frame tint when not flashing from a hit.
        if (visual != null && !inHitFlash)
            visual.color = IsInvincible ? dodgeTint : originalSpriteColor;
    }

    bool CanControl() => body != null && body.simulated &&
        movement != null && movement.isActiveAndEnabled &&
        isActiveAndEnabled;

    public bool TryDodge(float horizontal)
    {
        if (!CanControl() || (Time.timeScale <= 0f && !inSlowMo) || IsDodging || Time.time < readyAt)
            return false;

        bool hasInput = Mathf.Abs(horizontal) > .01f;
        float facing = visual != null && visual.flipX ? -1f : 1f;
        direction = hasInput ? Mathf.Sign(horizontal) : (neutralBackstep ? -facing : facing);
        // Keep facing the enemy during a neutral backstep; only flip when actively stepping with A/D.
        if (hasInput && visual != null) visual.flipX = direction < 0f;

        elapsed = 0f;
        remaining = Mathf.Max(.02f, duration);
        readyAt = Time.time + remaining + Mathf.Max(0f, cooldown);
        afterimageTimer = 0f;
        knockbackRemaining = 0f;

        previousCollisionMode = body.collisionDetectionMode;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        if (enableAfterimages)
            SpawnAfterimage(afterimageColor, afterimageLifetime);
        return true;
    }

    void FixedUpdate()
    {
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
            if (visual != null && !inHitFlash) visual.color = originalSpriteColor;
        }
    }

    /// <summary>Called when an enemy attack overlaps the player during dodge i-frames.</summary>
    public void OnPerfectDodge(string attackLabel)
    {
        if (Time.unscaledTime - lastPerfectDodgeAt < 0.18f) return;
        lastPerfectDodgeAt = Time.unscaledTime;

        UnityEngine.Debug.Log($"[Dodge] 完美闪避了{attackLabel}！");

        if (enableAfterimages)
            SpawnAfterimage(perfectDodgeFlashColor, afterimageLifetime * 1.4f);

        if (enablePerfectDodgeSlowMo)
        {
            var timeSlow = GetComponent<TimeSlow>();
            if (timeSlow != null)
            {
                timeSlow.TriggerPerfectDodgeSlow(perfectDodgeTimeScale, perfectDodgeSlowDuration);
                if (visual != null && !inHitFlash) StartCoroutine(PerfectDodgeFlashRoutine());
            }
            else if (!inSlowMo && Time.timeScale > 0.5f)
            {
                StartCoroutine(PerfectDodgeSlowMoRoutine());
            }
        }
    }

    IEnumerator PerfectDodgeFlashRoutine()
    {
        if (visual != null && !inHitFlash) visual.color = perfectDodgeFlashColor;
        yield return new WaitForSecondsRealtime(0.14f);
        if (visual != null && !inHitFlash)
            visual.color = IsInvincible ? dodgeTint : originalSpriteColor;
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

    IEnumerator PerfectDodgeSlowMoRoutine()
    {
        inSlowMo = true;
        float prevScale = Time.timeScale;
        Time.timeScale = Mathf.Min(prevScale, perfectDodgeTimeScale);
        if (visual != null && !inHitFlash) visual.color = perfectDodgeFlashColor;

        yield return new WaitForSecondsRealtime(perfectDodgeSlowDuration);

        // Only restore if game wasn't paused while in slow-mo.
        if (Time.timeScale > 0f)
            Time.timeScale = prevScale;
        inSlowMo = false;
        if (visual != null && !inHitFlash)
            visual.color = IsInvincible ? dodgeTint : originalSpriteColor;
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
        elapsed = 0f;
        bufferUntil = 0f;
        if (visual != null && !inHitFlash) visual.color = originalSpriteColor;
    }

    void OnDisable()
    {
        CancelDodge();
        if (inSlowMo)
        {
            if (Time.timeScale > 0f) Time.timeScale = 1f;
            inSlowMo = false;
        }
        inHitFlash = false;
    }

    void OnDestroy()
    {
        for (int i = 0; i < ghostPool.Count; i++)
            if (ghostPool[i].go != null) Destroy(ghostPool[i].go);
    }
}
