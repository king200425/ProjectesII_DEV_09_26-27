using UnityEngine;

public class SkillUnlockInteractable : MonoBehaviour
{
    public enum SkillType { Q, E }

    public SkillType skill = SkillType.Q;
    public KeyCode interactKey = KeyCode.F;
    public string prompt = "Pulsa F para desbloquear Q";
    public string unlockedMessage = "Q DESBLOQUEADA";
    public Sprite lockedSprite;
    public Sprite unlockedSprite;

    private bool playerInRange;
    private bool unlocked;
    private float messageTimer;
    private SpriteRenderer spriteRenderer;
    private Collider2D trigger;

    void Awake()
    {
        spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
        trigger = GetComponent<Collider2D>();
        if (spriteRenderer != null && lockedSprite != null)
        {
            spriteRenderer.sprite = lockedSprite;
            spriteRenderer.color = Color.white;
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerHealth>() != null)
            playerInRange = true;
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerHealth>() != null)
            playerInRange = false;
    }

    void Update()
    {
        if (unlocked || Time.timeScale == 0f)
            return;

        if (playerInRange && Input.GetKeyDown(interactKey))
            Unlock();
    }

    void Unlock()
    {
        unlocked = true;

        if (skill == SkillType.Q)
        {
            SkillUnlockState.SetQUnlocked(true);
            unlockedMessage = "Q DESBLOQUEADA";
        }
        else
        {
            SkillUnlockState.SetEchoUnlocked(true);
            unlockedMessage = "E DESBLOQUEADA";
        }

        if (spriteRenderer != null && unlockedSprite != null)
        {
            spriteRenderer.sprite = unlockedSprite;
            spriteRenderer.color = Color.white;
        }

        if (trigger != null)
            trigger.enabled = false;

        messageTimer = 2.5f;
    }

    void OnGUI()
    {
        if (unlocked)
        {
            if (messageTimer > 0f)
            {
                messageTimer -= Time.unscaledDeltaTime;
                DrawMessage(unlockedMessage);
            }
            return;
        }

        if (playerInRange)
            DrawMessage(prompt);
    }

    void DrawMessage(string text)
    {
        float width = 460f;
        float height = 46f;
        Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 96f, width, height);

        GUI.color = new Color(0.05f, 0.03f, 0.08f, 0.85f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;

        var style = new GUIStyle(GUI.skin.label);
        style.alignment = TextAnchor.MiddleCenter;
        style.fontSize = 18;
        style.normal.textColor = Color.white;
        GUI.Label(rect, text, style);
    }
}
