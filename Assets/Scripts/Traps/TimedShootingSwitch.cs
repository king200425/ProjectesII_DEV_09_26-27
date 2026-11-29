using UnityEngine;

public class TimedShootingSwitch : MonoBehaviour
{
    public TimedSwitchGroup group;
    public SpriteRenderer visual;
    public SpriteRenderer statusLight;
    public Sprite idleSprite;
    public Sprite hitSprite;
    public Sprite unlockedSprite;
    public Color idleColor = new Color(.6f, .65f, 1f);
    public Color hitColor = new Color(1f, .4f, 1f);
    public Color unlockedColor = new Color(.3f, 1f, .55f);
    public bool IsLit { get; private set; }

    private float pulse;
    private Vector3 initialScale;
    private bool initialized;

    void Awake() => Initialize();
    void Initialize()
    {
        if (initialized) return;
        if (visual == null) visual = GetComponent<SpriteRenderer>();
        initialScale = visual != null ? visual.transform.localScale : Vector3.one;
        initialized = true;
        ApplyVisual();
    }

    public bool Hit() => group != null && group.RegisterHit(this);

    public void SetLit(bool lit)
    {
        Initialize();
        IsLit = lit;
        pulse = lit ? 1f : 0f;
        ApplyVisual();
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;
        pulse = Mathf.MoveTowards(pulse, 0f, Time.deltaTime * 6f);
        ApplyVisual();
    }

    void ApplyVisual()
    {
        Color color = group != null && group.IsActivated ? unlockedColor : IsLit ? hitColor : idleColor;
        if (visual != null)
        {
            Sprite sprite = group != null && group.IsActivated ? unlockedSprite : IsLit ? hitSprite : idleSprite;
            if (sprite != null) visual.sprite = sprite;
            visual.color = Color.Lerp(color, Color.white, pulse * .5f);
            visual.transform.localScale = initialScale * (1f + pulse * .1f);
        }
        if (statusLight != null) statusLight.color = color;
    }
}
