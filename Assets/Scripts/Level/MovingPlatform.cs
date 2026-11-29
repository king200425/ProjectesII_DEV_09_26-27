using UnityEngine;

[DefaultExecutionOrder(20)]
public class MovingPlatform : MonoBehaviour
{
    [Tooltip("Use offsets from the platform's starting position instead of world coordinates.")]
    public bool relativeToStart;
    public Vector3 pointA;
    public Vector3 pointB;
    [Min(0f)] public float speed = 2f;

    public Vector2 CurrentVelocity { get; private set; }

    private Rigidbody2D body;
    private Collider2D surface;
    private Rigidbody2D rider;
    private Collider2D riderCollider;
    private Vector3 origin;
    private float progress;
    private int direction = 1;

    private Vector3 StartPoint => relativeToStart ? origin + pointA : pointA;
    private Vector3 EndPoint => relativeToStart ? origin + pointB : pointB;

    void Awake()
    {
        origin = transform.position;
        surface = GetComponent<Collider2D>();
        body = GetComponent<Rigidbody2D>();
        if (body == null)
            body = gameObject.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.simulated = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
    }

    void Start()
    {
        body.position = StartPoint;
    }

    void FixedUpdate()
    {
        float distance = Vector3.Distance(StartPoint, EndPoint);
        float scale = TimeSlowPrototype.IsSlowed ? 0f : TimeSlowPrototype.WorldScale * TimeSlow.WorldScale;
        if (distance >= 0.01f)
        {
            progress += direction * Mathf.Max(0f, speed) * scale * Time.fixedDeltaTime / distance;
            if (progress >= 1f)
            {
                progress = 1f;
                direction = -1;
            }
            else if (progress <= 0f)
            {
                progress = 0f;
                direction = 1;
            }
        }

        Vector2 nextPosition = Vector3.Lerp(StartPoint, EndPoint, progress);
        Vector2 nextVelocity = (nextPosition - body.position) / Time.fixedDeltaTime;
        CarryRider(nextVelocity);
        CurrentVelocity = nextVelocity;
        body.MovePosition(nextPosition);
    }

    void CarryRider(Vector2 velocity)
    {
        if (rider == null || riderCollider == null || surface == null)
            return;

        Bounds feet = riderCollider.bounds;
        Bounds top = surface.bounds;
        float gap = feet.min.y - top.max.y;
        // Only support a player standing on top. A jump or walking off releases them immediately.
        if (!rider.simulated || !riderCollider.enabled || gap < -0.12f || gap > 0.12f ||
            feet.max.x <= top.min.x || feet.min.x >= top.max.x ||
            rider.linearVelocity.y > Mathf.Max(0f, CurrentVelocity.y) + 0.5f)
        {
            ClearRider();
            return;
        }

        // Match vertical velocity in the physics step, including the downward trip and reversals.
        // Horizontal input and jumping remain under the player's own controller.
        rider.position += new Vector2(velocity.x * Time.fixedDeltaTime, 0f);
        rider.linearVelocity = new Vector2(rider.linearVelocity.x, velocity.y);
    }

    void OnCollisionEnter2D(Collision2D collision) => FindRider(collision);
    void OnCollisionStay2D(Collision2D collision) => FindRider(collision);

    void FindRider(Collision2D collision)
    {
        var player = collision.collider.GetComponentInParent<PlayerHealth>();
        if (player == null || surface == null)
            return;
        var playerBody = collision.collider.attachedRigidbody;
        if (playerBody == null || playerBody.bodyType != RigidbodyType2D.Dynamic)
            return;
        float gap = collision.collider.bounds.min.y - surface.bounds.max.y;
        if (Mathf.Abs(gap) <= 0.12f &&
            playerBody.linearVelocity.y <= Mathf.Max(0f, CurrentVelocity.y) + 0.5f)
        {
            rider = playerBody;
            riderCollider = collision.collider;
        }
    }

    void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.collider == riderCollider)
            ClearRider();
    }

    void ClearRider()
    {
        rider = null;
        riderCollider = null;
    }

    void OnDisable()
    {
        ClearRider();
        CurrentVelocity = Vector2.zero;
        if (body != null)
            body.linearVelocity = Vector2.zero;
    }

    void OnDrawGizmosSelected()
    {
        Vector3 offset = relativeToStart ? (Application.isPlaying ? origin : transform.position) : Vector3.zero;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(offset + pointA, offset + pointB);
        Gizmos.DrawWireSphere(offset + pointA, 0.12f);
        Gizmos.DrawWireSphere(offset + pointB, 0.12f);
    }
}
