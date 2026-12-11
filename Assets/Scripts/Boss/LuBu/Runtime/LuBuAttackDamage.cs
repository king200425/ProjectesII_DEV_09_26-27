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
    [Header("Wall clearance (not the attack area)")]
    public Vector2 bodyOffset = new Vector2(0, 0.26f);
    public Vector2 bodySize = new Vector2(0.28f, 0.48f);

    [Header("Edit each AttackRange child separately for its strike")]
    [InspectorName("Hit 1 Area (0:04)")]
    public PolygonCollider2D hitArea;
    [InspectorName("Hit 2 Area (0:07)")]
    public PolygonCollider2D secondHitArea;
    [InspectorName("Hit 3 Area (Slam)")]
    public PolygonCollider2D thirdHitArea;
    [Header("Ground impact (third strike only)")]
    public PolygonCollider2D groundImpactArea;
    [Header("Jump landing only")]
    public PolygonCollider2D jumpLandingArea;
    public LayerMask targetLayers = ~0;
    [Header("Tutorial / Invincible Player Feedback")]
    public bool feedbackOnInvinciblePlayer = true;

    readonly List<RaycastHit2D> obstacles = new List<RaycastHit2D>();
    readonly List<Collider2D> overlaps = new List<Collider2D>();
    readonly HashSet<PlayerHealth> victims = new HashSet<PlayerHealth>();
    readonly HashSet<GameObject> invincibleVictims = new HashSet<GameObject>();
    SpriteRenderer visual;
    Rigidbody2D body;
    Animator animator;
    CameraShake cameraShake;
    LuBuCombatVFX combatVFX;
    Vector2 stepDirection;
    float remainingStep;

    void Awake()
    {
        visual = GetComponent<SpriteRenderer>();
        body = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        cameraShake = FindFirstObjectByType<CameraShake>();
        combatVFX = GetComponent<LuBuCombatVFX>();
        SyncHitAreaFacing();
    }

    void LateUpdate() { SyncHitAreaFacing(); }

    void SyncHitAreaFacing()
    {
        if (visual == null) visual = GetComponent<SpriteRenderer>();
        float sign = visual != null && visual.flipX ? -1 : 1;
        var flash = GetComponent<LuBuBladeFlash>();
        if (flash != null) flash.SyncFacing();
        // A hit area parented beneath its slash inherits the same position, rotation,
        // scale and facing. Do not mirror it a second time.
        bool followsSlash = flash != null && flash.firstSlash != null && hitArea != null &&
            hitArea.transform.IsChildOf(flash.firstSlash.transform);
        if (!followsSlash) MirrorArea(hitArea, sign);
        MirrorArea(secondHitArea, sign);
        MirrorArea(thirdHitArea, sign);
    }

    static void MirrorArea(PolygonCollider2D area, float sign)
    {
        if (area == null) return;
        Vector3 scale = area.transform.localScale;
        scale.x = Mathf.Abs(scale.x) * sign;
        area.transform.localScale = scale;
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
        combatVFX?.PlayLunge();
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
            stepDistance * Time.deltaTime * TimeSlow.WorldScale * CombatHitFeel.EnemyTimeScale / Mathf.Max(0.01f, stepDuration)));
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
                obstacle.CompareTag("Player") ||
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
        if (strike < 1 || strike > 3) return;
        GetComponent<LuBuBladeFlash>()?.Play(strike);
        combatVFX?.PlaySlashSparks(strike);
        Advance(remainingStep);
        PolygonCollider2D area = strike == 1 ? hitArea : strike == 2 ? secondHitArea : thirdHitArea;
        SyncHitAreaFacing();
        var filter = new ContactFilter2D { useLayerMask = true,
            layerMask = targetLayers, useTriggers = true };
        Physics2D.SyncTransforms();
        victims.Clear();
        invincibleVictims.Clear();
        CollectPlayers(area, filter);
        if (strike == 3) CollectPlayers(groundImpactArea, filter);
        // Both shapes contribute to one set, so overlapping players take only one hit.
        foreach (PlayerHealth player in victims) player.TakeDamage();
        NotifyInvinciblePlayers(strike);
    }

    public void OnLuBuJumpLand()
    {
        if (!Application.isPlaying || !isActiveAndEnabled) return;
        SyncHitAreaFacing();
        Physics2D.SyncTransforms();
        victims.Clear();
        invincibleVictims.Clear();
        var filter = new ContactFilter2D { useLayerMask = true,
            layerMask = targetLayers, useTriggers = true };
        CollectPlayers(jumpLandingArea, filter);
        foreach (PlayerHealth player in victims) player.TakeDamage();
        NotifyInvinciblePlayers(0);
        if (cameraShake == null) cameraShake = FindFirstObjectByType<CameraShake>();
        if (cameraShake != null) cameraShake.Shake();
        combatVFX?.PlayJumpLanding();
    }

    void CollectPlayers(PolygonCollider2D area, ContactFilter2D filter)
    {
        if (area == null || !area.isActiveAndEnabled) return;
        int count = Physics2D.OverlapCollider(area, filter, overlaps);
        for (int i = 0; i < count; i++)
        {
            PlayerHealth player = overlaps[i].GetComponentInParent<PlayerHealth>();
            if (player != null && player.isActiveAndEnabled)
            {
                victims.Add(player);
                continue;
            }

            if (feedbackOnInvinciblePlayer)
            {
                Transform root = overlaps[i].attachedRigidbody != null
                    ? overlaps[i].attachedRigidbody.transform
                    : overlaps[i].transform;
                if (root.CompareTag("Player"))
                    invincibleVictims.Add(root.gameObject);
            }
        }
    }

    void NotifyInvinciblePlayers(int strike)
    {
        if (!feedbackOnInvinciblePlayer || invincibleVictims.Count == 0) return;

        string label = strike == 3 ? "第3击重击" : strike > 0 ? $"第{strike}击普攻" : "跳砸";
        foreach (GameObject playerObj in invincibleVictims)
        {
            var dodge = playerObj.GetComponent<TutorialPlayerDodge>();
            if (dodge != null && dodge.IsInvincible)
            {
                dodge.OnPerfectDodge(label);
                continue;
            }

            if (dodge != null)
                dodge.OnInvincibleHit(transform.position, label);
            else
                UnityEngine.Debug.Log($"[LuBu] {label}命中玩家（当前无敌测试中，未扣血）");

            if (cameraShake == null) cameraShake = FindFirstObjectByType<CameraShake>();
            if (cameraShake != null) cameraShake.Shake();
        }
    }

    void OnDisable() { remainingStep = 0; }

    void OnDrawGizmosSelected()
    {
        DrawArea(hitArea, new Color(1, 0.35f, 0, 0.8f));
        DrawArea(secondHitArea, new Color(0, 0.8f, 1, 0.8f));
        DrawArea(thirdHitArea, new Color(1, .9f, .2f, .8f));
        DrawArea(jumpLandingArea, new Color(1, .2f, .5f, .8f));
        DrawArea(groundImpactArea, new Color(1, .3f, .1f, .8f));
    }

    static void DrawArea(PolygonCollider2D area, Color color)
    {
        if (area == null) return;
        Matrix4x4 previous = Gizmos.matrix;
        Gizmos.matrix = area.transform.localToWorldMatrix;
        Gizmos.color = color;
        for (int path = 0; path < area.pathCount; path++)
        {
            Vector2[] points = area.GetPath(path);
            for (int i = 0; i < points.Length; i++)
                Gizmos.DrawLine(points[i] + area.offset,
                    points[(i + 1) % points.Length] + area.offset);
        }
        Gizmos.matrix = previous;
    }
}


