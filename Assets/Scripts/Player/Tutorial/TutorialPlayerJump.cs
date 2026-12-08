using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Space-only, single ground jump. No wall jump or double jump.</summary>
[DefaultExecutionOrder(-20)]
[RequireComponent(typeof(Rigidbody2D))]
public sealed class TutorialPlayerJump : MonoBehaviour
{
    public float jumpForce = 20f;
    public float lowJumpMultiplier = .5f;
    public float normalGravity = 5f;
    public float fallGravityMultiplier = 1.4f;
    public float groundCheckRadius = .15f;
    public LayerMask groundLayer = 8;
    public bool IsGrounded { get; private set; }

    Rigidbody2D rb;
    Transform groundCheck;
    Animator animator;
    readonly List<Collider2D> groundHits = new List<Collider2D>();
    bool jumpPressed, jumpReleased, canShortenJump;
    bool waitingForTakeoff, wasGrounded, hasBeenAirborne;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        groundCheck = transform.Find("GroundCheck");
        animator = GetComponentInChildren<Animator>();
    }

    void Update()
    {
        if (Time.timeScale <= 0) { jumpPressed = jumpReleased = false; return; }
        jumpPressed |= Input.GetKeyDown(KeyCode.Space);
        jumpReleased |= Input.GetKeyUp(KeyCode.Space);
    }

    bool CheckGround()
    {
        if (groundCheck == null) return false;
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(groundLayer);
        gameObject.scene.GetPhysicsScene2D().OverlapCircle(groundCheck.position, groundCheckRadius, filter, groundHits);
        foreach (var hit in groundHits)
            if (hit != null && hit.attachedRigidbody != rb) return true;
        return false;
    }

    void FixedUpdate()
    {
        bool touchingGround = CheckGround();
        if (!touchingGround) hasBeenAirborne = true;
        if (waitingForTakeoff && (!touchingGround || rb.linearVelocity.y <= 0))
            waitingForTakeoff = false;
        IsGrounded = touchingGround && !waitingForTakeoff && rb.linearVelocity.y <= .1f;
        if (IsGrounded && !wasGrounded && hasBeenAirborne)
        {
            animator?.ResetTrigger("JumpTrigger");
            animator?.SetTrigger("LandTrigger");
            hasBeenAirborne = false;
        }
        wasGrounded = IsGrounded;
        if (jumpPressed && IsGrounded)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            waitingForTakeoff = true;
            IsGrounded = false;
            canShortenJump = true;
            animator?.ResetTrigger("LandTrigger");
            animator?.SetTrigger("JumpTrigger");
        }
        jumpPressed = false;
        if (jumpReleased && canShortenJump && rb.linearVelocity.y > 0)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * lowJumpMultiplier);
            canShortenJump = false;
        }
        jumpReleased = false;
        rb.gravityScale = rb.linearVelocity.y < 0 ? normalGravity * fallGravityMultiplier : normalGravity;
        if (animator == null) return;
        animator.SetBool("isGrounded", IsGrounded);
        animator.SetFloat("verticalSpeed", rb.linearVelocity.y);
    }

    void OnDisable()
    {
        jumpPressed = jumpReleased = canShortenJump = false;
        waitingForTakeoff = wasGrounded = hasBeenAirborne = false;
    }
}
