using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Self-building Phantom Blade Zero (影之刃零) style top Boss HUD for Lu Bu:
/// - Sleek dark-ink & crimson health bar with golden-white delayed damage trail
/// - Thin golden posture (杀气/架势) bar underneath that flashes when staggered
/// - Defeat banner ("吕布已败 · 按 R 重新挑战")
/// Zero manual scene Canvas wiring required.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(LuBuHealth))]
public sealed class LuBuBossHUD : MonoBehaviour
{
    [Header("Display")]
    public string bossTitle = "LU BU, WARLORD OF RUIN";
    public string staggerText = "STAGGERED  ·  BONUS DAMAGE";
    public string defeatTitle = "BOSS DEFEATED";
    public string retryHint = "PRESS R TO RETRY";
    [Min(0f)] public float trailDelay = 0.25f;
    [Min(0.1f)] public float trailDrainSpeed = 0.55f;

    LuBuHealth health;
    GameObject canvasObj;
    Image hpFill;
    Image hpTrail;
    Image hpBorder;
    Image postureFill;
    Text staggerLabel;
    CanvasGroup defeatGroup;

    float delayedHp = 1f;
    float trailWait;
    float flashTimer;
    float defeatFade;

    static Sprite whitePixelSprite;

    void Awake()
    {
        health = GetComponent<LuBuHealth>();
    }

    void OnEnable()
    {
        if (health != null)
        {
            health.Damaged += OnDamaged;
            health.Staggered += OnStaggered;
            health.StaggerRecovered += OnStaggerRecovered;
            health.Defeated += OnDefeated;
        }
    }

    void OnDisable()
    {
        if (health != null)
        {
            health.Damaged -= OnDamaged;
            health.Staggered -= OnStaggered;
            health.StaggerRecovered -= OnStaggerRecovered;
            health.Defeated -= OnDefeated;
        }
    }

    void Start()
    {
        BuildHUD();
    }

    void OnDamaged(float amount, bool isHeavy)
    {
        if (delayedHp <= health.HealthFraction + 0.001f)
            trailWait = trailDelay;
        flashTimer = isHeavy ? 0.22f : 0.12f;
    }

    void OnStaggered()
    {
        if (staggerLabel != null) staggerLabel.gameObject.SetActive(true);
    }

    void OnStaggerRecovered()
    {
        if (staggerLabel != null) staggerLabel.gameObject.SetActive(false);
    }

    void OnDefeated()
    {
        if (staggerLabel != null) staggerLabel.gameObject.SetActive(false);
    }

    void Update()
    {
        if (health == null || hpFill == null) return;

        float dt = Time.unscaledDeltaTime;
        float hp = health.HealthFraction;
        hpFill.fillAmount = hp;

        if (delayedHp > hp)
        {
            if (trailWait > 0f) trailWait -= dt;
            else delayedHp = Mathf.MoveTowards(delayedHp, hp, dt * trailDrainSpeed);
        }
        else
        {
            delayedHp = hp;
        }
        hpTrail.fillAmount = delayedHp;

        // Subtle crimson/white border flash on hit.
        if (flashTimer > 0f)
        {
            flashTimer = Mathf.Max(0f, flashTimer - dt);
            hpBorder.color = Color.Lerp(new Color(0.55f, 0.48f, 0.36f, 0.9f), new Color(1f, 0.32f, 0.24f, 1f), flashTimer / 0.22f);
        }
        else
        {
            hpBorder.color = new Color(0.55f, 0.48f, 0.36f, 0.9f);
        }

        // Posture bar (golden-amber when intact, pulsing crimson when staggered).
        if (postureFill != null)
        {
            postureFill.fillAmount = health.PostureFraction;
            if (health.IsStaggered)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f);
                if (staggerLabel != null)
                    staggerLabel.color = new Color(1f, Mathf.Lerp(0.45f, 0.92f, pulse), 0.25f, 1f);
            }
        }

        // Fade in defeat banner.
        if (health.IsDead && defeatGroup != null)
        {
            defeatFade = Mathf.Min(1f, defeatFade + dt * 1.4f);
            defeatGroup.alpha = defeatFade;
        }
    }

    static Sprite GetWhiteSprite()
    {
        if (whitePixelSprite != null) return whitePixelSprite;
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        whitePixelSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
        return whitePixelSprite;
    }

    void BuildHUD()
    {
        canvasObj = new GameObject("LuBu_BossHUD_Canvas");
        var canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        var scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null) uiFont = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 28);

        // Top anchor container
        var root = CreateRect("TopBar", canvasObj.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(780f, 92f));

        // Boss Name
        var titleObj = CreateRect("BossTitle", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(600f, 34f));
        var titleTxt = titleObj.gameObject.AddComponent<Text>();
        titleTxt.text = bossTitle;
        titleTxt.font = uiFont;
        titleTxt.fontSize = 26;
        titleTxt.fontStyle = FontStyle.Bold;
        titleTxt.alignment = TextAnchor.MiddleCenter;
        titleTxt.color = new Color(0.95f, 0.92f, 0.86f, 0.96f);
        var titleShadow = titleObj.gameObject.AddComponent<Shadow>();
        titleShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        titleShadow.effectDistance = new Vector2(2f, -2f);

        // Health Bar Border & Background (sleek sharp Phantom Blade Zero style)
        var borderRect = CreateRect("HP_Border", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(760f, 20f));
        hpBorder = AddImage(borderRect.gameObject, new Color(0.55f, 0.48f, 0.36f, 0.9f));

        var bgRect = CreateRect("HP_Bg", borderRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(754f, 14f));
        AddImage(bgRect.gameObject, new Color(0.08f, 0.07f, 0.08f, 0.94f));

        // Delayed white-gold damage trail
        var trailRect = CreateRect("HP_Trail", bgRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(754f, 14f));
        hpTrail = AddFilledBar(trailRect.gameObject, new Color(1f, 0.88f, 0.62f, 0.92f));

        // Main crimson HP fill
        var fillRect = CreateRect("HP_Fill", bgRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(754f, 14f));
        hpFill = AddFilledBar(fillRect.gameObject, new Color(0.82f, 0.11f, 0.10f, 1f));

        // Thin Posture / Shaqi Bar directly underneath HP bar
        var pBgRect = CreateRect("Posture_Bg", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(640f, 6f));
        AddImage(pBgRect.gameObject, new Color(0.08f, 0.07f, 0.08f, 0.85f));

        var pFillRect = CreateRect("Posture_Fill", pBgRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(636f, 4f));
        postureFill = AddFilledBar(pFillRect.gameObject, new Color(0.98f, 0.76f, 0.22f, 0.95f));

        // Stagger status callout
        var stagRect = CreateRect("StaggerLabel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(460f, 28f));
        staggerLabel = stagRect.gameObject.AddComponent<Text>();
        staggerLabel.text = staggerText;
        staggerLabel.font = uiFont;
        staggerLabel.fontSize = 20;
        staggerLabel.fontStyle = FontStyle.Bold;
        staggerLabel.alignment = TextAnchor.MiddleCenter;
        staggerLabel.color = new Color(1f, 0.82f, 0.28f, 1f);
        stagRect.gameObject.AddComponent<Shadow>().effectColor = Color.black;
        stagRect.gameObject.SetActive(false);

        // Defeat Banner (center screen, hidden until defeated)
        var defeatRect = CreateRect("DefeatBanner", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1920f, 170f));
        defeatGroup = defeatRect.gameObject.AddComponent<CanvasGroup>();
        defeatGroup.alpha = 0f;
        defeatGroup.blocksRaycasts = false;
        AddImage(defeatRect.gameObject, new Color(0.04f, 0.02f, 0.03f, 0.78f));

        var defTitleRect = CreateRect("DefeatTitle", defeatRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(900f, 64f));
        var defTxt = defTitleRect.gameObject.AddComponent<Text>();
        defTxt.text = defeatTitle;
        defTxt.font = uiFont;
        defTxt.fontSize = 52;
        defTxt.fontStyle = FontStyle.Bold;
        defTxt.alignment = TextAnchor.MiddleCenter;
        defTxt.color = new Color(0.98f, 0.80f, 0.34f, 1f);
        defTitleRect.gameObject.AddComponent<Shadow>().effectColor = new Color(0.5f, 0.05f, 0.05f, 0.9f);

        var hintRect = CreateRect("RetryHint", defeatRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(500f, 34f));
        var hintTxt = hintRect.gameObject.AddComponent<Text>();
        hintTxt.text = retryHint;
        hintTxt.font = uiFont;
        hintTxt.fontSize = 22;
        hintTxt.alignment = TextAnchor.MiddleCenter;
        hintTxt.color = new Color(0.88f, 0.86f, 0.82f, 0.9f);
    }

    static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static Image AddImage(GameObject go, Color color)
    {
        var img = go.AddComponent<Image>();
        img.sprite = GetWhiteSprite();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static Image AddFilledBar(GameObject go, Color color)
    {
        var img = AddImage(go, color);
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)Image.OriginHorizontal.Left;
        img.fillAmount = 1f;
        return img;
    }

    void OnDestroy()
    {
        if (canvasObj != null) Destroy(canvasObj);
    }
}
