using UnityEngine;

/// <summary>
/// Independent basic movement for the tutorial player.
/// Automatically faces the nearby Boss within combat range (with backward-walk animation)
/// so spacing, slashing, and backstepping feel like a true 2D Soulslike.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public sealed class TutorialPlayerMovement : MonoBehaviour
{
    [Min(0)] public float moveSpeed = 5f;
    public SpriteRenderer playerSprite;

    [Header("Boss Lock-On Facing (一定范围内自动面朝 Boss)")]
    public bool faceBossInRange = true;
    [Min(1f)] public float bossFaceRange = 9f;

    public bool IsFacingBoss { get; private set; }

    Rigidbody2D rb;
    Animator animator;
    TutorialPlayerDodge dodge;
    TutorialEmpoweredAttackVFX counter;
    bool hasInputFocus = true;
    Transform bossTarget;
    float horizontal;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
        dodge = GetComponent<TutorialPlayerDodge>();
        counter = GetComponent<TutorialEmpoweredAttackVFX>();
    }

    void Start()
    {
        ResolveBoss();
    }

    void ResolveBoss()
    {
        var lubu = FindFirstObjectByType<LuBuBossAI>();
        if (lubu != null) bossTarget = lubu.transform;
    }

    void Update()
    {
        if (!hasInputFocus || Time.timeScale <= 0f) { horizontal = 0f; return; }

        horizontal = (Input.GetKey(KeyCode.D) ? 1f : 0f) -
                     (Input.GetKey(KeyCode.A) ? 1f : 0f);

        if (faceBossInRange && bossTarget == null)
            ResolveBoss();

        IsFacingBoss = false;
        bool isMovingBackward = false;

        if (dodge == null || !dodge.IsDodging)
        {
            if (faceBossInRange && bossTarget != null && bossTarget.gameObject.activeInHierarchy &&
                Vector2.Distance(transform.position, bossTarget.position) <= bossFaceRange)
            {
                float dx = bossTarget.position.x - transform.position.x;
                if (Mathf.Abs(dx) > 0.08f && playerSprite != null)
                    playerSprite.flipX = dx < 0f;

                IsFacingBoss = true;
                float facingSign = playerSprite != null && playerSprite.flipX ? -1f : 1f;
                isMovingBackward = horizontal != 0f && Mathf.Sign(horizontal) != facingSign;
            }
            else if (horizontal != 0f && playerSprite != null)
            {
                playerSprite.flipX = horizontal < 0f;
            }
        }

        if (animator == null) return;
        animator.SetBool("isMoving", horizontal != 0f);
        animator.SetBool("isMovingBackward", isMovingBackward);
        animator.SetFloat("runSpeedMultiplier", 1f);
    }

    void FixedUpdate()
    {
        if (!hasInputFocus) { ClearMovement(); return; }
        if (counter != null && counter.IsTracking) return;
        if (dodge != null && dodge.IsDodging) return;
        rb.linearVelocity = new Vector2(horizontal * moveSpeed, rb.linearVelocity.y);
    }

    void ClearMovement()
    {
        horizontal = 0f;
        if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    void OnEnable() => hasInputFocus = Application.isFocused;

    void OnApplicationFocus(bool focused)
    {
        hasInputFocus = focused;
        ClearMovement();
    }

    void OnDisable() => ClearMovement();
}
