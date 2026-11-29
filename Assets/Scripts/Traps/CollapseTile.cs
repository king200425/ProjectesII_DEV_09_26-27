using System.Collections;
using UnityEngine;

public class CollapseTile : MonoBehaviour
{
    [Header("Timing")]
    [Min(0.1f)] public float collapseDelay = 1.1f;
    [Min(0.1f)] public float respawnDelay = 4.5f;
    [Min(0.1f)] public float fallDistance = 2.5f;
    public float shakeAmount = 0.05f;
    public bool triggerOnPlayerContact = true;

    [Header("References")]
    public SpriteRenderer visual;
    public Collider2D solidCollider;

    private Vector3 visualStart;
    private Color startColor;
    private bool triggered;
    private bool fallen;
    private float timer;
    private CollapseBridge bridge;

    public bool IsReady => !triggered && !fallen;
    public bool HasFallen => fallen;

    void Awake()
    {
        bridge = GetComponentInParent<CollapseBridge>();

        if (visual == null)
            visual = GetComponentInChildren<SpriteRenderer>();
        if (solidCollider == null)
            solidCollider = GetComponent<Collider2D>();

        if (visual != null)
        {
            visualStart = visual.transform.localPosition;
            startColor = visual.color;
        }
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        TryCollision(collision);
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        TryCollision(collision);
    }

    void TryCollision(Collision2D collision)
    {
        if (collision.collider.GetComponentInParent<PlayerHealth>() == null)
            return;

        // Only count contact at the top surface, not brushing the side of the bridge.
        float topY = solidCollider != null
            ? solidCollider.bounds.max.y
            : transform.position.y + 0.3f;

        bool fromAbove = false;
        foreach (ContactPoint2D contact in collision.contacts)
        {
            if (contact.point.y >= topY - 0.15f)
            {
                fromAbove = true;
                break;
            }
        }

        if (!fromAbove)
            return;

        if (bridge != null)
            bridge.NotifyPlayerOnTile(this);
        else
            TryTrigger(collision.collider);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        TryTrigger(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        TryTrigger(other);
    }

    void TryTrigger(Collider2D other)
    {
        if (!triggerOnPlayerContact || triggered || fallen)
            return;

        if (other.GetComponentInParent<PlayerHealth>() == null)
            return;

        ActivateWithDelay(0f);
    }

    public void ActivateWithDelay(float delay)
    {
        if (triggered || fallen)
            return;

        triggered = true;
        timer = -Mathf.Max(0f, delay);
    }

    void Update()
    {
        if (!triggered || fallen)
            return;

        float worldScale = Mathf.Max(0.02f, TimeSlow.WorldScale);
        timer += Time.deltaTime * worldScale;

        float progress = Mathf.Clamp01(timer / Mathf.Max(0.1f, collapseDelay));

        if (visual != null)
        {
            visual.color = Color.Lerp(startColor, new Color(0.8f, 0.25f, 0.15f, 1f), progress * 0.55f);
            float shake = Mathf.Sin(timer * 45f) * shakeAmount * progress;
            visual.transform.localPosition = visualStart + new Vector3(shake, 0f, 0f);
        }

        if (timer >= collapseDelay)
            StartCoroutine(FallAndRespawn());
    }

    IEnumerator FallAndRespawn()
    {
        fallen = true;
        triggered = false;

        if (solidCollider != null)
            solidCollider.enabled = false;

        Vector3 start = visual != null ? visual.transform.localPosition : Vector3.zero;
        Vector3 end = start + Vector3.down * fallDistance;
        float t = 0f;

        while (t < 0.45f)
        {
            t += Time.deltaTime * Mathf.Max(0.02f, TimeSlow.WorldScale);
            if (visual != null)
                visual.transform.localPosition = Vector3.Lerp(start, end, t / 0.45f);
            yield return null;
        }

        if (visual != null)
            visual.enabled = false;

        yield return new WaitForSeconds(respawnDelay);

        RestoreVisualAndCollision();
        fallen = false;
    }

    public void RestoreTile()
    {
        StopAllCoroutines();
        triggered = false;
        fallen = false;
        timer = 0f;
        RestoreVisualAndCollision();
    }

    void RestoreVisualAndCollision()
    {
        if (visual != null)
        {
            visual.transform.localPosition = visualStart;
            visual.color = startColor;
            visual.enabled = true;
        }
        if (solidCollider != null) solidCollider.enabled = true;
    }
}
