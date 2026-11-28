using UnityEngine;

public class TurretLaserBolt : MonoBehaviour
{
    public float speed = 9f;
    public float lifetime = 5f;
    public Vector2 direction = Vector2.right;

    private float life;

    void Start()
    {
        life = lifetime;
    }

    void Update()
    {
        life -= Time.deltaTime * TimeSlow.WorldScale;
        if (life <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        float step = speed * TimeSlow.WorldScale * Time.deltaTime;
        Vector2 dir = direction.sqrMagnitude > 0.0001f
            ? direction.normalized
            : (Vector2)transform.right;

        if (step <= 0f)
            return;

        // Swept ray prevents fast bolts from tunneling through thin walls.
        RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position, dir, step);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform))
                continue;

            PlayerHealth health = hit.collider.GetComponentInParent<PlayerHealth>();
            if (health != null)
            {
                health.TakeDamage();
                Destroy(gameObject);
                return;
            }

            // Ignore triggers unless they are actual physical blocking geometry.
            if (hit.collider.isTrigger)
                continue;

            Destroy(gameObject);
            return;
        }

        transform.position += (Vector3)(dir * step);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
        if (health != null)
        {
            health.TakeDamage();
            Destroy(gameObject);
            return;
        }

        if (other.gameObject.layer == LayerMask.NameToLayer("Ground"))
            Destroy(gameObject);
    }
}
