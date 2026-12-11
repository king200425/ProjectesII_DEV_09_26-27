using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class BossEnergyOrb : MonoBehaviour
{
    public Sprite[] frames;
    [Min(.1f)] public float speed = 8f;
    [Min(.01f)] public float hitRadius = .68f;
    [Min(.1f)] public float lifetime = 6f;
    [Min(1)] public float framesPerSecond = 12f;
    public LayerMask blockingLayers = 1 << 3;
    [Header("Impact explosion")]
    [Min(.1f)] public float explosionDuration = .45f;
    [Min(.1f)] public float explosionSize = 1f;
    public Vector2 Direction { get; private set; }
    public Transform Owner { get; private set; }
    public bool HasImpacted { get; private set; }
    readonly RaycastHit2D[] hits = new RaycastHit2D[64];
    SpriteRenderer visual;
    float age;

    void Awake() { visual = GetComponent<SpriteRenderer>(); }
    public void Launch(Vector2 direction, Transform owner)
    {
        Direction = direction.sqrMagnitude > .0001f ? direction.normalized : Vector2.down;
        Owner = owner;
    }
    void Update()
    {
        float delta = Time.deltaTime * TimeSlow.WorldScale;
        if (delta <= 0) return;
        age += delta;
        if (frames != null && frames.Length > 0) visual.sprite = frames[(int)(age * framesPerSecond) % frames.Length];
        if (HasImpacted)
            return;
        if (age >= lifetime) { Destroy(gameObject); return; }
        float distance = speed * delta;
        var filter = new ContactFilter2D { useTriggers = true };
        int count = Physics2D.CircleCast(transform.position,hitRadius,Direction,filter,hits,distance);
        float nearest = float.PositiveInfinity;
        PlayerHealth victim = null;
        for (int i = 0; i < count; i++)
        {
            Collider2D collider = hits[i].collider;
            if (collider == null || collider.transform.IsChildOf(transform) ||
                (Owner != null && collider.transform.IsChildOf(Owner))) continue;
            PlayerHealth player = collider.GetComponentInParent<PlayerHealth>();
            bool wall = !collider.isTrigger && (blockingLayers.value & (1 << collider.gameObject.layer)) != 0;
            if (player == null && !wall) continue;
            if (hits[i].distance < nearest) { nearest = hits[i].distance; victim = player; }
        }
        if (nearest <= distance)
        {
            transform.position += (Vector3)(Direction * nearest);
            HasImpacted = true;
            BossEnergyImpact.Spawn(transform.position,visual,hitRadius*2*explosionSize,explosionDuration,frames);
            visual.enabled = false;
            if (victim != null) victim.TakeDamage();
            Destroy(gameObject);
        }
        else transform.position += (Vector3)(Direction * distance);
    }
}
