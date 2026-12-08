using UnityEngine;

/// <summary>Independent basic movement for the tutorial player.</summary>
[RequireComponent(typeof(Rigidbody2D))]
public sealed class TutorialPlayerMovement : MonoBehaviour
{
    [Min(0)] public float moveSpeed = 5f;
    public SpriteRenderer playerSprite;
    Rigidbody2D rb;
    Animator animator;
    TutorialPlayerDodge dodge;
    float horizontal;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
        dodge = GetComponent<TutorialPlayerDodge>();
    }

    void Update()
    {
        if (Time.timeScale <= 0) { horizontal = 0; return; }
        horizontal = (Input.GetKey(KeyCode.D) ? 1f : 0f) -
                     (Input.GetKey(KeyCode.A) ? 1f : 0f);
        if (horizontal != 0 && (dodge == null || !dodge.IsDodging) && playerSprite != null)
            playerSprite.flipX = horizontal < 0;
        if (animator == null) return;
        animator.SetBool("isMoving", horizontal != 0);
        animator.SetBool("isMovingBackward", false);
        animator.SetFloat("runSpeedMultiplier", 1f);
    }

    void FixedUpdate()
    {
        if (dodge != null && dodge.IsDodging) return;
        rb.linearVelocity = new Vector2(horizontal * moveSpeed, rb.linearVelocity.y);
    }
}
