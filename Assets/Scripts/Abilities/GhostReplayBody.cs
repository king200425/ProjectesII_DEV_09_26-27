using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(20)]
public class GhostReplayBody : MonoBehaviour
{
    // Keep the echo out of ordinary world raycasts; only the player treats it as support.
    public const int CollisionLayer = 2;
    [SerializeField] private Rigidbody2D body;
    [SerializeField] private BoxCollider2D solidCollider;

    public bool IsSolid { get; private set; }
    public Collider2D SolidCollider => solidCollider;
    public Vector2 CurrentVelocity { get; private set; }

    private List<RecordedFrame> frames;
    private int frameIndex;
    private float startedAt;
    private Rigidbody2D rider;
    private Collider2D riderCollider;
    private PlayerJump riderJump;
    private readonly List<Collider2D> overlappingPlayers = new List<Collider2D>();

    void Awake() => ConfigureWaitingBody();

    public void ConfigureWaitingBody()
    {
        if (body == null) body = GetComponent<Rigidbody2D>();
        if (body == null) body = gameObject.AddComponent<Rigidbody2D>();
        if (solidCollider == null) solidCollider = GetComponent<BoxCollider2D>();
        if (solidCollider == null)
        {
            solidCollider = gameObject.AddComponent<BoxCollider2D>();
            solidCollider.size = new Vector2(1.2f, 1.6f);
            solidCollider.offset = new Vector2(0f, .3f);
        }
        gameObject.layer = CollisionLayer;
        solidCollider.isTrigger = false;
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.useFullKinematicContacts = false;
        StopSolid();
    }

    public void BeginReplay(List<RecordedFrame> clip, PlayerRecorder owner)
    {
        if (body == null || solidCollider == null) ConfigureWaitingBody();
        frames = clip;
        frameIndex = 0;
        startedAt = Time.time;
        if (owner != null)
        {
            var ownerCollider = owner.GetComponent<Collider2D>();
            if (ownerCollider != null)
            {
                Vector3 scale = transform.lossyScale;
                Vector2 center = ownerCollider.bounds.center - owner.transform.position;
                Vector2 size = ownerCollider.bounds.size;
                if (ownerCollider is BoxCollider2D box)
                {
                    Vector3 ownerScale = box.transform.lossyScale;
                    size = new Vector2(box.size.x * Mathf.Abs(ownerScale.x), box.size.y * Mathf.Abs(ownerScale.y));
                    center = box.transform.TransformPoint(box.offset) - owner.transform.position;
                }
                solidCollider.size = new Vector2(size.x / Mathf.Max(.001f, Mathf.Abs(scale.x)), size.y / Mathf.Max(.001f, Mathf.Abs(scale.y)));
                solidCollider.offset = new Vector2(center.x / scale.x, center.y / scale.y);
            }
        }
        transform.position = clip[0].position;
        body.position = clip[0].position;
        body.simulated = true;
        solidCollider.enabled = true;
        IsSolid = true;
        Physics2D.SyncTransforms();
        overlappingPlayers.Clear();
        foreach (var other in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
        {
            if (other == solidCollider || !other.isActiveAndEnabled || other.attachedRigidbody == body) continue;
            if (other.GetComponentInParent<PlayerHealth>() == null)
            {
                Physics2D.IgnoreCollision(solidCollider, other, true);
                continue;
            }
            // A short recording may end where it started. Do not eject a player already inside the marker.
            if (solidCollider.Distance(other).isOverlapped)
            {
                Physics2D.IgnoreCollision(solidCollider, other, true);
                overlappingPlayers.Add(other);
            }
        }
    }

    public bool CanSupport(Collider2D player, Vector2 probe)
    {
        return IsSolid && solidCollider != null && solidCollider.enabled && player != null &&
            !Physics2D.GetIgnoreCollision(solidCollider, player) && probe.y >= solidCollider.bounds.max.y - .05f;
    }

    void FixedUpdate()
    {
        if (!IsSolid || frames == null || Time.timeScale <= 0f) return;
        for (int i = overlappingPlayers.Count - 1; i >= 0; i--)
        {
            var player = overlappingPlayers[i];
            if (player == null) { overlappingPlayers.RemoveAt(i); continue; }
            if (!player.isActiveAndEnabled || (player.attachedRigidbody != null && !player.attachedRigidbody.simulated)) continue;
            var separation = solidCollider.Distance(player);
            if (!separation.isOverlapped && separation.distance > .02f)
            {
                Physics2D.IgnoreCollision(solidCollider, player, false);
                overlappingPlayers.RemoveAt(i);
            }
        }

        float elapsed = Mathf.Clamp(Time.fixedTime - startedAt, 0f, frames[frames.Count - 1].time);
        while (frameIndex < frames.Count - 2 && frames[frameIndex + 1].time < elapsed) frameIndex++;
        var a = frames[frameIndex]; var b = frames[frameIndex + 1];
        Vector2 target = Vector3.Lerp(a.position, b.position, Mathf.InverseLerp(a.time, b.time, elapsed));
        Vector2 delta = target - body.position;
        Vector2 velocity = delta / Time.fixedDeltaTime;
        if (delta.sqrMagnitude > 2.25f)
        {
            ClearRider(); body.position = target; transform.position = new Vector3(target.x, target.y, transform.position.z);
        }
        else
        {
            CarryRider(delta, velocity);
            body.MovePosition(target);
        }
        CurrentVelocity = velocity;
    }

    void CarryRider(Vector2 delta, Vector2 velocity)
    {
        if (rider == null || riderCollider == null) return;
        Bounds feet = riderCollider.bounds, top = solidCollider.bounds;
        float gap = feet.min.y - top.max.y;
        float tolerance = .12f + Mathf.Abs(CurrentVelocity.y) * Time.fixedDeltaTime;
        if (!rider.simulated || !riderCollider.isActiveAndEnabled || (riderJump != null && riderJump.DidJumpThisStep) ||
            Mathf.Abs(gap) > tolerance || feet.max.x <= top.min.x || feet.min.x >= top.max.x ||
            rider.linearVelocity.y > Mathf.Max(0f, CurrentVelocity.y) + .5f)
        { ClearRider(); return; }
        rider.position += new Vector2(delta.x, 0f);
        rider.linearVelocity = new Vector2(rider.linearVelocity.x, velocity.y);
    }

    void OnCollisionEnter2D(Collision2D collision) => FindRider(collision);
    void OnCollisionStay2D(Collision2D collision) => FindRider(collision);
    void FindRider(Collision2D collision)
    {
        if (!IsSolid) return;
        var health = collision.collider.GetComponentInParent<PlayerHealth>();
        if (health == null) { Physics2D.IgnoreCollision(solidCollider, collision.collider, true); return; }
        var playerBody = collision.collider.attachedRigidbody;
        var jump = health.GetComponent<PlayerJump>();
        if (playerBody == null || playerBody.bodyType != RigidbodyType2D.Dynamic || (jump != null && jump.DidJumpThisStep)) return;
        float gap = collision.collider.bounds.min.y - solidCollider.bounds.max.y;
        if (Mathf.Abs(gap) <= .12f && playerBody.linearVelocity.y <= Mathf.Max(0f, CurrentVelocity.y) + .5f)
        { rider = playerBody; riderCollider = collision.collider; riderJump = jump; }
    }
    void OnCollisionExit2D(Collision2D collision) { if (collision.collider == riderCollider) ClearRider(); }
    void ClearRider() { rider = null; riderCollider = null; riderJump = null; }

    public void FinishReplay(Vector3 finalPosition)
    {
        StopSolid();
        if (body != null) body.position = finalPosition;
        transform.position = finalPosition;
    }

    public void StopSolid()
    {
        IsSolid = false; frames = null; CurrentVelocity = Vector2.zero; ClearRider(); overlappingPlayers.Clear();
        if (solidCollider != null) solidCollider.enabled = false;
        if (body != null) { body.linearVelocity = Vector2.zero; body.simulated = false; }
    }
    void OnDisable() => StopSolid();
}
