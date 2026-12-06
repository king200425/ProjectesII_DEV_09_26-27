using System.Collections.Generic;
using UnityEngine;

/// <summary>Animation events drive each short step and its matching melee hit.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class LuBuAttackDamage : MonoBehaviour
{
    [Header("Forward step per strike (world units)")]
    [Min(0)] public float stepDistance = 0.2f;
    [Min(0.01f)] public float stepDuration = 1f / 12f;
    public LayerMask blockingLayers = 9; // Default + Ground in this project.
    public Vector2 bodyOffset = new Vector2(0, 0.26f);
    public Vector2 bodySize = new Vector2(0.28f, 0.48f);

    [Header("Melee area, relative to the foot pivot")]
    public Vector2 hitOffset = new Vector2(0.28f, 0.3f);
    public Vector2 hitSize = new Vector2(0.8f, 0.65f);
    public LayerMask targetLayers = ~0;

    readonly List<RaycastHit2D> obstacles = new List<RaycastHit2D>();
    readonly List<Collider2D> overlaps = new List<Collider2D>();
    readonly HashSet<PlayerHealth> victims = new HashSet<PlayerHealth>();
    SpriteRenderer visual;
    Rigidbody2D body;
    Animator animator;
    Vector2 stepDirection;
    float remainingStep;

    void Awake()
    {
        visual = GetComponent<SpriteRenderer>();
        body = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
    }

    Vector2 Facing
    {
        get
        {
            if (visual == null) visual = GetComponent<SpriteRenderer>();
            float sign = visual != null && visual.flipX ? -1 : 1;
            if (transform.lossyScale.x < 0) sign = -sign;
            return (Vector2)transform.right * sign;
        }
    }

    // Clip frames 3 and 6 start a one-frame anticipation step.
    public void OnLuBuLunge()
    {
        if (!Application.isPlaying || !isActiveAndEnabled) return;
        stepDirection = Facing;
        remainingStep = stepDistance;
    }

    void Update()
    {
        if (remainingStep <= 0) return;
        if (animator != null && (!animator.isActiveAndEnabled ||
            animator.IsInTransition(0) ||
            !animator.GetCurrentAnimatorStateInfo(0).IsName("LuBu_Attack")))
        {
            remainingStep = 0;
            return;
        }
        Advance(Mathf.Min(remainingStep,
            stepDistance * Time.deltaTime / Mathf.Max(0.01f, stepDuration)));
    }

    void Advance(float requested)
    {
        if (requested <= 0) return;
        const float skin = 0.01f;
        Vector3 scale = transform.lossyScale;
        Vector2 size = Vector2.Scale(bodySize,
            new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        var filter = new ContactFilter2D { useLayerMask = true,
            layerMask = blockingLayers, useTriggers = false };
        int count = Physics2D.BoxCast(transform.TransformPoint(bodyOffset), size,
            transform.eulerAngles.z, stepDirection, filter, obstacles, requested + skin);
        float allowed = requested;
        for (int i = 0; i < count; i++)
        {
            Collider2D obstacle = obstacles[i].collider;
            if (obstacle == null || obstacle.transform.IsChildOf(transform) ||
                obstacle.GetComponentInParent<PlayerHealth>() != null) continue;
            allowed = Mathf.Min(allowed, Mathf.Max(0, obstacles[i].distance - skin));
        }
        Vector2 movement = stepDirection * allowed;
        if (body != null) body.position += movement;
        else transform.position += (Vector3)movement;
        remainingStep = allowed < requested ? 0 : Mathf.Max(0, remainingStep - requested);
    }

    // Clip frames 4 and 7: one damage attempt per player, per strike.
    public void OnLuBuHit(int strike)
    {
        if (!Application.isPlaying || !isActiveAndEnabled) return;
        if (strike != 1 && strike != 2) return;
        Advance(remainingStep);
        float facingSign = visual != null && visual.flipX ? -1 : 1;
        Vector2 center = transform.TransformPoint(
            new Vector2(hitOffset.x * facingSign, hitOffset.y));
        Vector3 scale = transform.lossyScale;
        Vector2 size = Vector2.Scale(hitSize,
            new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        var filter = new ContactFilter2D { useLayerMask = true,
            layerMask = targetLayers, useTriggers = true };
        Physics2D.SyncTransforms();
        int count = Physics2D.OverlapBox(center, size, transform.eulerAngles.z, filter, overlaps);
        victims.Clear();
        for (int i = 0; i < count; i++)
        {
            PlayerHealth player = overlaps[i].GetComponentInParent<PlayerHealth>();
            if (player != null && player.isActiveAndEnabled && victims.Add(player))
                player.TakeDamage();
        }
    }

    void OnDisable() { remainingStep = 0; }

    void OnDrawGizmosSelected()
    {
        if (visual == null) visual = GetComponent<SpriteRenderer>();
        float sign = visual != null && visual.flipX ? -1 : 1;
        Matrix4x4 previous = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1, 0.35f, 0, 0.8f);
        Gizmos.DrawWireCube(new Vector3(hitOffset.x * sign, hitOffset.y, 0), hitSize);
        Gizmos.matrix = previous;
    }
}
