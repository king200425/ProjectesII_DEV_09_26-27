using UnityEngine;

public class WallTurretShooting : MonoBehaviour
{
    [Header("Sweep")]
    public Transform headPivot;
    public Transform muzzle;
    public float startAngle = -45f;
    public float endAngle = -135f;
    [Min(0.1f)] public float cycleDuration = 4f;

    [Header("Fire")]
    public GameObject boltPrefab;
    public float fireInterval = 0.55f;
    public float minFireDistance = 3f;

    private float phase;
    private float nextShot;
    private Transform player;

    void Start()
    {
        nextShot = 0.35f;
        PlayerHealth health = FindFirstObjectByType<PlayerHealth>();
        if (health != null)
            player = health.transform;
    }

    void Update()
    {
        if (headPivot == null)
            return;

        // Ping-pong 0 -> 1 -> 0 over cycleDuration seconds.
        phase = Mathf.Repeat(
            phase + Time.deltaTime * TimeSlow.WorldScale / Mathf.Max(0.1f, cycleDuration),
            1f);
        float sweep = Mathf.PingPong(phase * 2f, 1f);
        float angle = Mathf.Lerp(startAngle, endAngle, sweep);
        headPivot.rotation = Quaternion.Euler(0f, 0f, angle);

        nextShot -= Time.deltaTime * TimeSlow.WorldScale;

        if (nextShot <= 0f)
        {
            if (player == null || muzzle == null ||
                Vector2.Distance(player.position, muzzle.position) >= minFireDistance)
                Fire();

            nextShot = fireInterval;
        }
    }

    void Fire()
    {
        if (boltPrefab == null || muzzle == null)
            return;

        Vector2 direction = muzzle.right;
        GameObject bolt = Instantiate(boltPrefab, muzzle.position, Quaternion.identity);
        bolt.transform.right = direction;

        TurretLaserBolt laser = bolt.GetComponent<TurretLaserBolt>();
        if (laser != null)
            laser.direction = direction;
    }
}
