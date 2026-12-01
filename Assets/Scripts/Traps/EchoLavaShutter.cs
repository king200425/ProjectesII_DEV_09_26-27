using UnityEngine;

[DisallowMultipleComponent]
public sealed class EchoLavaShutter : MonoBehaviour
{
    [Header("分身机关")]
    public ShotPressureSwitch activationSwitch;
    [Header("挡板")]
    public Transform leftLeaf;
    public Transform rightLeaf;
    public Vector3 leftClosedPosition;
    public Vector3 rightClosedPosition;
    [Min(0.01f)] public float closeSeconds = 0.45f;
    [Header("残余岩浆")]
    public Transform lavaStream;
    public Collider2D lavaCollider;
    [Min(0.01f)] public float drainSeconds = 0.3f;
    public SpriteRenderer statusLight;
    [Header("像素外观")]
    public SpriteRenderer flowRenderer;
    public SpriteRenderer[] flowSplashes;
    public SpriteRenderer receiverVisual;
    public Sprite receiverUnlockedSprite;

    public bool IsClosed { get; private set; }
    public bool IsSafe => IsClosed && lavaCollider != null && !lavaCollider.enabled;

    Vector3 leftOpenPosition;
    Vector3 rightOpenPosition;
    Vector3 streamPosition;
    Vector3 streamScale;
    float streamHeight;
    float elapsed;
    bool requested;
    Sprite receiverIdleSprite;
    Color idleStatusColor;
    float flowClock;
    MaterialPropertyBlock flowProperties;
    static readonly int FlowOffset = Shader.PropertyToID("_FlowOffset");
    static readonly int AtlasRect = Shader.PropertyToID("_AtlasRect");

    void Awake()
    {
        if (receiverVisual != null) receiverIdleSprite = receiverVisual.sprite;
        if (statusLight != null) idleStatusColor = statusLight.color;
        if (leftLeaf != null) leftOpenPosition = leftLeaf.localPosition;
        if (rightLeaf != null) rightOpenPosition = rightLeaf.localPosition;
        if (lavaStream != null)
        {
            streamPosition = lavaStream.localPosition;
            streamScale = lavaStream.localScale;
            streamHeight = lavaCollider != null ? lavaCollider.bounds.size.y / Mathf.Abs(transform.lossyScale.y) : streamScale.y;
        }
        if (flowRenderer != null && flowRenderer.sprite != null)
        {
            flowProperties = new MaterialPropertyBlock();
            flowRenderer.GetPropertyBlock(flowProperties);
            Rect rect = flowRenderer.sprite.textureRect;
            Texture texture = flowRenderer.sprite.texture;
            flowProperties.SetVector(AtlasRect, new Vector4(rect.x / texture.width, rect.y / texture.height, rect.width / texture.width, rect.height / texture.height));
            flowRenderer.SetPropertyBlock(flowProperties);
        }
    }

    void OnEnable()
    {
        if (activationSwitch == null) return;
        activationSwitch.onActivated.AddListener(Close);
        activationSwitch.onDeactivated.AddListener(Open);
        if (activationSwitch.IsActive) Close();
        else Open();
    }

    void OnDisable()
    {
        if (activationSwitch != null) activationSwitch.onActivated.RemoveListener(Close);
        if (activationSwitch != null) activationSwitch.onDeactivated.RemoveListener(Open);
    }

    public void Close()
    {
        requested = true;
        if (receiverVisual != null && receiverUnlockedSprite != null) receiverVisual.sprite = receiverUnlockedSprite;
    }

    public void Open()
    {
        requested = false;
        elapsed = 0f;
        IsClosed = false;
        if (leftLeaf != null) leftLeaf.localPosition = leftOpenPosition;
        if (rightLeaf != null) rightLeaf.localPosition = rightOpenPosition;
        if (lavaStream != null)
        {
            lavaStream.localPosition = streamPosition;
            lavaStream.localScale = streamScale;
            lavaStream.gameObject.SetActive(true);
        }
        if (lavaCollider != null) lavaCollider.enabled = true;
        if (statusLight != null) statusLight.color = idleStatusColor;
        if (receiverVisual != null && receiverIdleSprite != null) receiverVisual.sprite = receiverIdleSprite;
        if (flowSplashes != null)
            foreach (var splash in flowSplashes)
                if (splash != null) { Color color = splash.color; color.a = 1f; splash.color = color; }
    }

    void Update()
    {
        if (flowProperties != null && flowRenderer != null && !IsSafe)
        {
            flowClock += Time.deltaTime * TimeSlow.WorldScale;
            flowProperties.SetFloat(FlowOffset, Mathf.Floor(flowClock * 40f) / 60f);
            flowRenderer.SetPropertyBlock(flowProperties);
        }
        if (!requested || IsSafe) return;
        elapsed += Time.deltaTime * TimeSlow.WorldScale;
        float closure = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / closeSeconds));
        if (leftLeaf != null) leftLeaf.localPosition = Vector3.Lerp(leftOpenPosition, leftClosedPosition, closure);
        if (rightLeaf != null) rightLeaf.localPosition = Vector3.Lerp(rightOpenPosition, rightClosedPosition, closure);
        if (elapsed < closeSeconds) return;

        IsClosed = true;
        float drained = Mathf.Clamp01((elapsed - closeSeconds) / drainSeconds);
        if (lavaStream != null)
        {
            Vector3 scale = streamScale;
            scale.y *= 1f - drained;
            lavaStream.localScale = scale;
            lavaStream.localPosition = streamPosition - Vector3.up * (streamHeight * drained * .5f);
        }
        if (flowSplashes != null)
            foreach (var splash in flowSplashes)
                if (splash != null) { Color color = splash.color; color.a = 1f - drained; splash.color = color; }
        if (drained < 1f) return;
        if (lavaCollider != null) lavaCollider.enabled = false;
        if (lavaStream != null) lavaStream.gameObject.SetActive(false);
        if (statusLight != null) statusLight.color = new Color(.25f, 1f, .55f, 1f);
    }
}
