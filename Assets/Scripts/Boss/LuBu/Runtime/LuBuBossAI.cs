using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tutorial Soulslike boss controller for Lu Bu.
/// Drives approach, readable windup, 3-hit combo (2 normal slashes + 1 heavy slam),
/// and a clear post-combo recovery window for players to practice dodging.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class LuBuBossAI : MonoBehaviour
{
    public enum State
    {
        Idle,
        Chase,
        Windup,
        ComboAttacking,
        JumpAnticipation,
        JumpAirborne,
        JumpLand,
        Recover,
        Staggered,
        Defeated
    }

    [Header("Target")]
    [Tooltip("Leave empty to automatically find the GameObject tagged 'Player'.")]
    public Transform target;

    [Header("Ranges (World Units)")]
    [Min(0.5f)] public float aggroRange = 12f;
    [Min(0.3f)] public float attackRange = 2.6f;
    [Min(0.5f)] public float maxVerticalDiff = 3.5f;

    [Header("Movement")]
    [Min(0f)] public float moveSpeed = 2.6f;
    public LayerMask blockingLayers = 9; // Default + Ground
    public Vector2 bodyOffset = new Vector2(0f, 0.26f);
    public Vector2 bodySize = new Vector2(0.28f, 0.48f);

    [Header("Tutorial Soulslike Rhythm")]
    [Tooltip("Short readable pause before starting the 3-hit combo.")]
    [Min(0f)] public float attackWindup = 0.42f;
    [Tooltip("Playback speed for Hit 1 & Hit 2 (lower = easier to read and dodge in tutorial).")]
    [Range(0.35f, 1.5f)] public float normalComboAnimSpeed = 0.65f;
    [Tooltip("Clear punish/recovery window after the 3rd heavy slam finishes.")]
    [Min(0f)] public float postComboRecovery = 1.5f;
    [Tooltip("Delay after combo ends before Lu Bu turns to face the player again.")]
    [Min(0f)] public float turnDelayAfterCombo = 0.4f;
    [Tooltip("If true, Lu Bu turns to face the player at the start of the 3rd heavy slam.")]
    public bool refaceOnThirdAttack = false;

    [Header("Jump Slam Attack (Gap Closer)")]
    public bool enableJumpAttack = true;
    [Min(1f)] public float jumpMinRange = 4.5f;
    [Min(2f)] public float jumpMaxRange = 10.5f;
    [Tooltip("How long the player must stay at mid/far range before Lu Bu considers jumping.")]
    [Min(0f)] public float jumpDistanceHoldTime = 0.75f;
    [Tooltip("Cooldown after a jump slam so Lu Bu doesn't spam jumps.")]
    [Min(0f)] public float jumpCooldown = 7f;
    [Range(0f, 1f)] public float jumpTriggerChance = 0.7f;
    [Tooltip("If the chance roll fails, wait this long before trying again.")]
    [Min(0.2f)] public float jumpRetryDelay = 1.5f;
    [Min(0.1f)] public float jumpAnticipationDuration = 0.35f;
    [Min(0.5f)] public float jumpHeight = 2.8f;
    [Min(1f)] public float jumpFallGravityMultiplier = 1.45f;
    [Min(1f)] public float jumpMaxDistance = 9.5f;
    [Min(0.1f)] public float jumpLandDuration = 0.38f;
    [Min(0f)] public float postJumpRecovery = 1.4f;

    public State CurrentState { get; private set; } = State.Idle;

    static readonly int AttackTriggerHash = Animator.StringToHash("Attack");
    static readonly int IdleStateHash = Animator.StringToHash("LuBu_Idle");
    static readonly int WalkStateHash = Animator.StringToHash("LuBu_Walk");
    static readonly int AttackStateHash = Animator.StringToHash("LuBu_Attack");
    static readonly int Attack3StateHash = Animator.StringToHash("LuBu_Attack3");
    static readonly int JumpAnticipationHash = Animator.StringToHash("LuBu_JumpAnticipation");
    static readonly int JumpRiseHash = Animator.StringToHash("LuBu_JumpRise");
    static readonly int JumpFallHash = Animator.StringToHash("LuBu_JumpFall");
    static readonly int JumpLandHash = Animator.StringToHash("LuBu_JumpLand");

    Animator animator;
    SpriteRenderer visual;
    Rigidbody2D body;
    Collider2D bodyCollider;
    LuBuAttackDamage attackDamage;
    LuBuCombatVFX combatVFX;

    readonly List<RaycastHit2D> obstacles = new List<RaycastHit2D>();

    float stateTimer;
    float currentRecoveryDuration;
    bool hasEnteredAttackAnim;
    bool refacedThird;

    // Jump slam runtime state
    float defaultGravityScale = 4f;
    float jumpReadyAt;
    float jumpRetryAt;
    float farRangeTimer;
    float lockedJumpTargetX;
    float jumpHorizontalVelocity;
    bool jumpFalling;
    float jumpAirTimer;
    float lastJumpWorldScale = 1f;

    void Awake()
    {
        animator = GetComponent<Animator>();
        visual = GetComponent<SpriteRenderer>();
        body = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<Collider2D>();
        attackDamage = GetComponent<LuBuAttackDamage>();
        combatVFX = GetComponent<LuBuCombatVFX>();

        if (body != null)
            defaultGravityScale = body.gravityScale > 0f ? body.gravityScale : 4f;

        if (attackDamage != null)
        {
            blockingLayers = attackDamage.blockingLayers;
            bodyOffset = attackDamage.bodyOffset;
            bodySize = attackDamage.bodySize;
        }
    }

    void Start()
    {
        ResolveTarget();
        currentRecoveryDuration = postComboRecovery;
        EnterState(State.Idle);
    }

    float EffectiveWorldScale => TimeSlow.WorldScale * CombatHitFeel.EnemyTimeScale;

    void FixedUpdate()
    {
        if (body == null || body.bodyType != RigidbodyType2D.Dynamic) return;

        if (CurrentState == State.JumpAirborne)
        {
            FixedUpdateJumpAirborne();
        }
        else
        {
            float ws = Mathf.Clamp(EffectiveWorldScale, 0.01f, 1f);
            body.gravityScale = defaultGravityScale * ws * ws;
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
        }
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;

        // Keep Lu Bu synced with TimeSlow.WorldScale * CombatHitFeel.EnemyTimeScale (decoupled slow-mo).
        if (CurrentState != State.ComboAttacking && animator != null)
            animator.speed = EffectiveWorldScale;

        if (target == null)
        {
            ResolveTarget();
            if (target == null)
            {
                PlayLocomotionState(IdleStateHash);
                return;
            }
        }

        switch (CurrentState)
        {
            case State.Idle:
                UpdateIdle();
                break;
            case State.Chase:
                UpdateChase();
                break;
            case State.Windup:
                UpdateWindup();
                break;
            case State.ComboAttacking:
                UpdateComboAttacking();
                break;
            case State.JumpAnticipation:
                UpdateJumpAnticipation();
                break;
            case State.JumpAirborne:
                UpdateJumpAirborne();
                break;
            case State.JumpLand:
                UpdateJumpLand();
                break;
            case State.Recover:
                UpdateRecover();
                break;
            case State.Staggered:
                UpdateStaggered();
                break;
            case State.Defeated:
                break;
        }
    }

    public void EnterStagger(float duration)
    {
        if (CurrentState == State.Defeated) return;
        combatVFX?.StopJumpTrail();
        if (body != null)
        {
            body.gravityScale = defaultGravityScale;
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
        }
        if (animator != null)
        {
            animator.ResetTrigger(AttackTriggerHash);
            animator.speed = TimeSlow.WorldScale;
            animator.Play(IdleStateHash, 0, 0f);
        }
        currentRecoveryDuration = Mathf.Max(0.2f, duration);
        CurrentState = State.Staggered;
        stateTimer = 0f;
    }

    public void OnBossDefeated()
    {
        combatVFX?.StopJumpTrail();
        CurrentState = State.Defeated;
        if (animator != null)
        {
            animator.ResetTrigger(AttackTriggerHash);
            animator.Play(IdleStateHash, 0, 0f);
        }
    }

    void UpdateStaggered()
    {
        PlayLocomotionState(IdleStateHash);
        stateTimer += Time.deltaTime * EffectiveWorldScale;
        if (stateTimer >= currentRecoveryDuration)
            EnterState(State.Idle);
    }

    void ResolveTarget()
    {
        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            target = playerObj.transform;
            IgnorePlayerBodyCollision(playerObj);
        }
    }

    void IgnorePlayerBodyCollision(GameObject playerObj)
    {
        if (bodyCollider == null || playerObj == null) return;
        foreach (Collider2D col in playerObj.GetComponentsInChildren<Collider2D>())
        {
            if (col != null && !col.isTrigger)
                Physics2D.IgnoreCollision(bodyCollider, col, true);
        }
    }

    void EnterState(State next)
    {
        CurrentState = next;
        stateTimer = 0f;

        switch (next)
        {
            case State.Idle:
                farRangeTimer = 0f;
                PlayLocomotionState(IdleStateHash);
                break;
            case State.Chase:
                farRangeTimer = 0f;
                PlayLocomotionState(WalkStateHash);
                break;
            case State.Windup:
                farRangeTimer = 0f;
                FaceTarget();
                PlayLocomotionState(IdleStateHash);
                break;
            case State.ComboAttacking:
                hasEnteredAttackAnim = false;
                refacedThird = false;
                currentRecoveryDuration = postComboRecovery;
                animator.ResetTrigger(AttackTriggerHash);
                animator.SetTrigger(AttackTriggerHash);
                break;
            case State.JumpAnticipation:
                farRangeTimer = 0f;
                FaceTarget();
                lockedJumpTargetX = target != null ? target.position.x : transform.position.x;
                animator.Play(JumpAnticipationHash, 0, 0f);
                break;
            case State.JumpAirborne:
                LaunchJump();
                break;
            case State.JumpLand:
                combatVFX?.StopJumpTrail();
                if (body != null)
                {
                    body.gravityScale = defaultGravityScale;
                    body.linearVelocity = Vector2.zero;
                }
                jumpReadyAt = Time.time + jumpCooldown;
                currentRecoveryDuration = postJumpRecovery;
                animator.Play(JumpLandHash, 0, 0f);
                break;
            case State.Recover:
                animator.speed = 1f;
                PlayLocomotionState(IdleStateHash);
                break;
        }
    }

    void UpdateIdle()
    {
        PlayLocomotionState(IdleStateHash);

        float dx = target.position.x - transform.position.x;
        float dy = Mathf.Abs(target.position.y - transform.position.y);

        if (Mathf.Abs(dx) > aggroRange || dy > maxVerticalDiff)
            return;

        FaceTarget();

        if (Mathf.Abs(dx) <= attackRange)
            EnterState(State.Windup);
        else
            EnterState(State.Chase);
    }

    void UpdateChase()
    {
        float dx = target.position.x - transform.position.x;
        float dy = Mathf.Abs(target.position.y - transform.position.y);
        float absDx = Mathf.Abs(dx);

        if (absDx > aggroRange * 1.25f || dy > maxVerticalDiff * 1.5f)
        {
            EnterState(State.Idle);
            return;
        }

        FaceTarget();

        if (absDx <= attackRange)
        {
            EnterState(State.Windup);
            return;
        }

        // Check if the player is keeping mid/far distance long enough to trigger a jump slam.
        if (ShouldTriggerJumpAttack(absDx, dy))
        {
            EnterState(State.JumpAnticipation);
            return;
        }

        PlayLocomotionState(WalkStateHash);

        float dir = Mathf.Sign(dx);
        float step = Mathf.Min(moveSpeed * Time.deltaTime * EffectiveWorldScale, absDx - attackRange * 0.9f);
        if (step > 0f)
            MoveHorizontal(dir, step);
    }

    bool ShouldTriggerJumpAttack(float absDx, float dy)
    {
        if (!enableJumpAttack || body == null) return false;
        if (Time.time < jumpReadyAt || Time.time < jumpRetryAt) return false;

        if (absDx >= jumpMinRange && absDx <= jumpMaxRange && dy <= maxVerticalDiff)
        {
            farRangeTimer += Time.deltaTime * EffectiveWorldScale;
            if (farRangeTimer >= jumpDistanceHoldTime)
            {
                farRangeTimer = 0f;
                if (Random.value <= jumpTriggerChance)
                    return true;

                jumpRetryAt = Time.time + jumpRetryDelay;
            }
        }
        else
        {
            farRangeTimer = Mathf.Max(0f, farRangeTimer - Time.deltaTime * EffectiveWorldScale * 2f);
        }

        return false;
    }

    void UpdateJumpAnticipation()
    {
        stateTimer += Time.deltaTime * EffectiveWorldScale;
        if (stateTimer >= jumpAnticipationDuration)
            EnterState(State.JumpAirborne);
    }

    void LaunchJump()
    {
        jumpFalling = false;
        jumpAirTimer = 0f;
        float ws = Mathf.Clamp(EffectiveWorldScale, 0.01f, 1f);
        lastJumpWorldScale = ws;

        float gUp = Mathf.Abs(Physics2D.gravity.y) * defaultGravityScale;
        float gDown = gUp * Mathf.Max(1f, jumpFallGravityMultiplier);
        float vy0 = Mathf.Sqrt(2f * gUp * Mathf.Max(0.5f, jumpHeight));
        float tUp = vy0 / Mathf.Max(0.01f, gUp);
        float tDown = Mathf.Sqrt(2f * Mathf.Max(0.5f, jumpHeight) / Mathf.Max(0.01f, gDown));
        float totalTime = Mathf.Max(0.15f, tUp + tDown);

        float dx = lockedJumpTargetX - transform.position.x;
        dx = Mathf.Clamp(dx, -jumpMaxDistance, jumpMaxDistance);
        jumpHorizontalVelocity = dx / totalTime;

        if (visual != null && Mathf.Abs(dx) > 0.05f)
            visual.flipX = dx < 0f;

        if (body != null)
        {
            body.gravityScale = defaultGravityScale * ws * ws;
            body.linearVelocity = new Vector2(jumpHorizontalVelocity * ws, vy0 * ws);
        }

        animator.Play(JumpRiseHash, 0, 0f);
        combatVFX?.PlayJumpTakeoff();
    }

    void FixedUpdateJumpAirborne()
    {
        float ws = Mathf.Clamp(EffectiveWorldScale, 0.01f, 1f);
        if (!Mathf.Approximately(ws, lastJumpWorldScale))
        {
            float ratio = ws / Mathf.Max(0.01f, lastJumpWorldScale);
            body.linearVelocity = new Vector2(body.linearVelocity.x * ratio, body.linearVelocity.y * ratio);
            lastJumpWorldScale = ws;
        }

        jumpAirTimer += Time.fixedDeltaTime * ws;

        // Prevent flying into walls mid-jump.
        if (Mathf.Abs(jumpHorizontalVelocity) > 0.01f)
        {
            float dir = Mathf.Sign(jumpHorizontalVelocity);
            float step = Mathf.Abs(jumpHorizontalVelocity) * Time.fixedDeltaTime * ws;
            if (IsBlockedHorizontally(dir, step))
                jumpHorizontalVelocity = 0f;
        }

        if (!jumpFalling && body.linearVelocity.y <= 0f)
        {
            jumpFalling = true;
            animator.Play(JumpFallHash, 0, 0f);
        }

        float activeBaseGravity = jumpFalling
            ? defaultGravityScale * Mathf.Max(1f, jumpFallGravityMultiplier)
            : defaultGravityScale;
        body.gravityScale = activeBaseGravity * ws * ws;
        body.linearVelocity = new Vector2(jumpHorizontalVelocity * ws, body.linearVelocity.y);

        // Land once falling back onto ground.
        if (jumpAirTimer >= 0.08f && body.linearVelocity.y <= 0.05f && IsGrounded())
            EnterState(State.JumpLand);
    }

    void UpdateJumpAirborne()
    {
        // Safety fallback in case physics fails to detect ground.
        stateTimer += Time.deltaTime * EffectiveWorldScale;
        if (stateTimer > 2.5f)
            EnterState(State.JumpLand);
    }

    void UpdateJumpLand()
    {
        stateTimer += Time.deltaTime * EffectiveWorldScale;
        if (stateTimer >= jumpLandDuration)
            EnterState(State.Recover);
    }

    bool IsBlockedHorizontally(float dir, float distance)
    {
        const float skin = 0.02f;
        Vector3 scale = transform.lossyScale;
        Vector2 size = Vector2.Scale(bodySize, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        var filter = new ContactFilter2D
        {
            useLayerMask = true,
            layerMask = blockingLayers,
            useTriggers = false
        };

        int count = Physics2D.BoxCast(
            transform.TransformPoint(bodyOffset),
            size,
            transform.eulerAngles.z,
            Vector2.right * dir,
            filter,
            obstacles,
            distance + skin);

        for (int i = 0; i < count; i++)
        {
            Collider2D obstacle = obstacles[i].collider;
            if (obstacle == null ||
                obstacle.transform.IsChildOf(transform) ||
                obstacle.CompareTag("Player") ||
                obstacle.GetComponentInParent<PlayerHealth>() != null)
            {
                continue;
            }
            return true;
        }
        return false;
    }

    bool IsGrounded()
    {
        const float checkDistance = 0.08f;
        Vector3 scale = transform.lossyScale;
        Vector2 size = Vector2.Scale(
            new Vector2(bodySize.x * 0.85f, 0.06f),
            new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        Vector2 origin = transform.TransformPoint(new Vector2(bodyOffset.x, 0.05f));
        var filter = new ContactFilter2D
        {
            useLayerMask = true,
            layerMask = blockingLayers,
            useTriggers = false
        };

        int count = Physics2D.BoxCast(origin, size, 0f, Vector2.down, filter, obstacles, checkDistance);
        for (int i = 0; i < count; i++)
        {
            Collider2D obstacle = obstacles[i].collider;
            if (obstacle == null ||
                obstacle.transform.IsChildOf(transform) ||
                obstacle.CompareTag("Player") ||
                obstacle.GetComponentInParent<PlayerHealth>() != null)
            {
                continue;
            }
            return true;
        }
        return false;
    }

    void UpdateWindup()
    {
        stateTimer += Time.deltaTime * EffectiveWorldScale;
        if (stateTimer >= attackWindup)
            EnterState(State.ComboAttacking);
    }

    void UpdateComboAttacking()
    {
        stateTimer += Time.deltaTime * EffectiveWorldScale;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        bool inAttack1Or2 = info.shortNameHash == AttackStateHash;
        bool inAttack3 = info.shortNameHash == Attack3StateHash;

        if (inAttack1Or2 || inAttack3)
            hasEnteredAttackAnim = true;

        // Slow down only the 2 fast opening slashes for tutorial readability; also respect decoupled enemy slow-mo.
        animator.speed = (inAttack1Or2 ? normalComboAnimSpeed : 1f) * EffectiveWorldScale;

        if (inAttack3 && refaceOnThirdAttack && !refacedThird)
        {
            FaceTarget();
            refacedThird = true;
        }

        // Wait until the full 2-hit + 3rd heavy slam sequence returns to Idle.
        if (hasEnteredAttackAnim && !inAttack1Or2 && !inAttack3 && !animator.IsInTransition(0))
        {
            EnterState(State.Recover);
            return;
        }

        // Safety fallback in case the Animator trigger was interrupted.
        if (!hasEnteredAttackAnim && stateTimer > 0.5f)
            EnterState(State.Recover);
    }

    void UpdateRecover()
    {
        PlayLocomotionState(IdleStateHash);
        stateTimer += Time.deltaTime * EffectiveWorldScale;

        if (stateTimer >= turnDelayAfterCombo)
            FaceTarget();

        if (stateTimer < currentRecoveryDuration)
            return;

        float absDx = Mathf.Abs(target.position.x - transform.position.x);
        float dy = Mathf.Abs(target.position.y - transform.position.y);

        if (absDx <= attackRange && dy <= maxVerticalDiff)
            EnterState(State.Windup);
        else if (absDx <= aggroRange && dy <= maxVerticalDiff)
            EnterState(State.Chase);
        else
            EnterState(State.Idle);
    }

    void FaceTarget()
    {
        if (target == null || visual == null) return;
        float dx = target.position.x - transform.position.x;
        if (Mathf.Abs(dx) < 0.05f) return;
        // In LuBuAttackDamage, flipX == false faces Right (+X), flipX == true faces Left (-X).
        visual.flipX = dx < 0f;
    }

    void PlayLocomotionState(int stateHash)
    {
        if (animator == null) return;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        if (info.shortNameHash == stateHash || animator.IsInTransition(0)) return;
        if (info.shortNameHash == AttackStateHash || info.shortNameHash == Attack3StateHash) return;
        animator.Play(stateHash, 0, 0f);
    }

    void MoveHorizontal(float dir, float requested)
    {
        const float skin = 0.01f;
        Vector3 scale = transform.lossyScale;
        Vector2 size = Vector2.Scale(bodySize, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        var filter = new ContactFilter2D
        {
            useLayerMask = true,
            layerMask = blockingLayers,
            useTriggers = false
        };

        int count = Physics2D.BoxCast(
            transform.TransformPoint(bodyOffset),
            size,
            transform.eulerAngles.z,
            Vector2.right * dir,
            filter,
            obstacles,
            requested + skin);

        float allowed = requested;
        for (int i = 0; i < count; i++)
        {
            Collider2D obstacle = obstacles[i].collider;
            if (obstacle == null ||
                obstacle.transform.IsChildOf(transform) ||
                obstacle.CompareTag("Player") ||
                obstacle.GetComponentInParent<PlayerHealth>() != null)
            {
                continue;
            }
            allowed = Mathf.Min(allowed, Mathf.Max(0f, obstacles[i].distance - skin));
        }

        Vector2 movement = new Vector2(dir * allowed, 0f);
        if (body != null) body.position += movement;
        else transform.position += (Vector3)movement;
    }

    void OnDisable()
    {
        combatVFX?.StopJumpTrail();
        if (animator != null) animator.speed = 1f;
        if (body != null) body.gravityScale = defaultGravityScale;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.45f);
        Gizmos.DrawWireSphere(transform.position, aggroRange);

        Gizmos.color = new Color(1f, 0.25f, 0.2f, 0.75f);
        Gizmos.DrawWireSphere(transform.position, attackRange);

        if (enableJumpAttack)
        {
            Gizmos.color = new Color(0.25f, 0.8f, 1f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, jumpMinRange);
            Gizmos.DrawWireSphere(transform.position, jumpMaxRange);
        }
    }
}
