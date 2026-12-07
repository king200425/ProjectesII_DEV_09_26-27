using System.Collections.Generic;
using UnityEngine;

/// <summary>Right-click horizontal dodge; ordinary physics still handles gravity and floors.</summary>
[DefaultExecutionOrder(10)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D))]
public sealed class PlayerDodge : MonoBehaviour
{
    [Header("Dodge")]
    [Min(.01f)] public float distance = 2.2f;
    [Min(.02f)] public float duration = .18f;
    [Min(0)] public float cooldown = .8f;
    [Min(0)] public float invincibleDuration = .14f;

    public bool IsDodging => isActiveAndEnabled && remaining > 0;
    public bool IsInvincible => IsDodging && elapsed < Mathf.Min(invincibleDuration, duration);
    public float CooldownRemaining => Mathf.Max(0, readyAt - Time.time);

    Rigidbody2D body;
    PlayerMovement movement;
    PlayerJump jump;
    PlayerAim aim;
    float remaining, elapsed, readyAt, direction;
    bool requested;
    CollisionDetectionMode2D previousCollisionMode;
    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        movement = GetComponent<PlayerMovement>();
        jump = GetComponent<PlayerJump>();
        aim = GetComponent<PlayerAim>();
    }

    void Update()
    {
        if (Time.timeScale <= 0) { requested = false; return; }
        if (Input.GetMouseButtonDown(1)) requested = true;
        if (!CanControl()) CancelDodge();
    }

    bool CanControl() => body != null && body.simulated &&
        movement != null && movement.isActiveAndEnabled &&
        (jump == null || !jump.onLadder);

    public bool TryDodge(float horizontal)
    {
        if (!CanControl() || Time.timeScale <= 0 || IsDodging || Time.time < readyAt)
            return false;
        direction = Mathf.Abs(horizontal) > .01f ? Mathf.Sign(horizontal) :
            aim != null && aim.playerSprite != null && aim.playerSprite.flipX ? -1 : 1;
        elapsed = 0;
        remaining = Mathf.Max(.02f, duration);
        readyAt = Time.time + remaining + Mathf.Max(0, cooldown);
        previousCollisionMode = body.collisionDetectionMode;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        return true;
    }

    void FixedUpdate()
    {
        if (requested)
        {
            requested = false;
            TryDodge(Input.GetAxisRaw("Horizontal"));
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
            travel = Mathf.Min(travel, Mathf.Max(0, hit.distance - .015f));
        }
        body.linearVelocity = new Vector2(direction * travel / dt, body.linearVelocity.y);
        remaining = Mathf.Max(0, remaining - dt);
        elapsed += dt;
        // Restore collision mode after the final movement step.
        if (remaining <= 0) body.collisionDetectionMode = previousCollisionMode;
    }

    public void CancelDodge()
    {
        if (remaining > 0 && body != null)
        {
            body.linearVelocity = new Vector2(0, body.linearVelocity.y);
            body.collisionDetectionMode = previousCollisionMode;
        }
        remaining = 0;
        elapsed = 0;
        requested = false;
    }

    void OnDisable() { CancelDodge(); }
}
