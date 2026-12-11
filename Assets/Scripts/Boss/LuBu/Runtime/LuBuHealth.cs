using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phantom Blade Zero (影之刃零) style Boss Health & Posture (杀气/架势) controller for Lu Bu.
/// - Tracks HP & Posture (breaking Posture staggers Lu Bu for bonus damage)
/// - Normal attacks chip HP/Posture; Perfect-Dodge Empowered attacks deal heavy HP & Posture breaks
/// - Plays a clean Soulslike defeat sequence with R-to-retry
/// </summary>
[DisallowMultipleComponent]
public sealed class LuBuHealth : MonoBehaviour
{
    [Header("Health & Posture (血量与架势条)")]
    [Min(1)] public float maxHealth = 1000f;
    [Min(1)] public float maxPosture = 150f;
    [Min(0.5f)] public float staggerDuration = 3.0f;
    [Range(1f, 3f)] public float staggeredDamageMultiplier = 1.5f;
    [Min(0f)] public float postureRegenDelay = 3.5f;
    [Min(0f)] public float postureRegenRate = 18f;

    [Header("Hit Feel (受击闪白与击退)")]
    [Min(0f)] public float lightKnockback = 0.14f;
    [Min(0f)] public float heavyKnockback = 0.34f;
    [Min(0.02f)] public float knockbackDuration = 0.09f;

    [Header("Defeat Presentation")]
    public KeyCode retryKey = KeyCode.R;

    public float CurrentHealth { get; private set; }
    public float CurrentPosture { get; private set; }
    public float HealthFraction => maxHealth > 0f ? Mathf.Clamp01(CurrentHealth / maxHealth) : 0f;
    public float PostureFraction => maxPosture > 0f ? Mathf.Clamp01(CurrentPosture / maxPosture) : 0f;
    public bool IsStaggered { get; private set; }
    public bool IsDead { get; private set; }

    public event Action<float, bool> Damaged;
    public event Action Staggered;
    public event Action StaggerRecovered;
    public event Action Defeated;

    static readonly int PropFlashAmount = Shader.PropertyToID("_FlashAmount");
    static readonly int PropFlashColor = Shader.PropertyToID("_FlashColor");

    LuBuBossAI bossAI;
    SpriteRenderer visual;
    Animator animator;
    Rigidbody2D body;
    CameraShake cameraShake;
    MaterialPropertyBlock flashBlock;

    Color baseColor = Color.white;
    float lastDamageTime = -10f;
    float staggerRemaining;
    float flashRemaining;
    Color currentFlashColor = Color.white;
    float knockbackRemaining;
    float knockbackVelocityX;

    void Awake()
    {
        CurrentHealth = maxHealth;
        CurrentPosture = maxPosture;
        bossAI = GetComponent<LuBuBossAI>();
        visual = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        body = GetComponent<Rigidbody2D>();
        cameraShake = FindFirstObjectByType<CameraShake>();
        flashBlock = new MaterialPropertyBlock();
        baseColor = Color.white;
        if (visual != null) visual.color = baseColor;
        ApplyFlash(0f, Color.white);
    }

    void ApplyFlash(float amount, Color color)
    {
        if (visual == null || flashBlock == null) return;
        visual.GetPropertyBlock(flashBlock);
        flashBlock.SetFloat(PropFlashAmount, amount);
        flashBlock.SetColor(PropFlashColor, color);
        visual.SetPropertyBlock(flashBlock);
    }

    void Update()
    {
        if (IsDead)
        {
            if (retryKey != KeyCode.None && Input.GetKeyDown(retryKey))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            return;
        }

        // Handle pure-white hit flash via shader _FlashAmount (runs on unscaled time so it shines during hit-stop!).
        if (flashRemaining > 0f)
        {
            flashRemaining = Mathf.Max(0f, flashRemaining - Time.unscaledDeltaTime);
            ApplyFlash(flashRemaining > 0f ? 1f : 0f, currentFlashColor);
        }

        if (Time.timeScale <= 0f) return;

        // Smooth directional hit recoil / knockback.
        if (knockbackRemaining > 0f)
        {
            float dt = Time.deltaTime;
            float step = knockbackVelocityX * (knockbackRemaining / Mathf.Max(0.02f, knockbackDuration)) * dt;
            knockbackRemaining = Mathf.Max(0f, knockbackRemaining - dt);
            if (body != null) body.position += new Vector2(step, 0f);
            else transform.position += new Vector3(step, 0f, 0f);
        }

        if (IsStaggered)
        {
            staggerRemaining -= Time.deltaTime;
            if (visual != null && flashRemaining <= 0f)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
                ApplyFlash(pulse * 0.25f, new Color(1f, 0.82f, 0.32f, 1f));
            }

            if (staggerRemaining <= 0f)
            {
                IsStaggered = false;
                CurrentPosture = maxPosture;
                ApplyFlash(0f, Color.white);
                StaggerRecovered?.Invoke();
            }
            return;
        }

        // Regenerate posture if not hit recently.
        if (CurrentPosture < maxPosture && Time.time - lastDamageTime >= postureRegenDelay)
        {
            CurrentPosture = Mathf.Min(maxPosture, CurrentPosture + postureRegenRate * Time.deltaTime);
        }
    }

    public void TakeDamage(float healthDamage, float postureDamage = 10f, bool isHeavy = false, Vector3? hitPoint = null, float hitDirX = 0f)
    {
        if (IsDead || healthDamage <= 0f) return;

        lastDamageTime = Time.time;
        bool staggerBonus = IsStaggered;
        float finalDamage = staggerBonus ? healthDamage * staggeredDamageMultiplier : healthDamage;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - finalDamage);

        // 03. Pure-white silhouette flash!
        currentFlashColor = Color.white;
        flashRemaining = isHeavy ? 0.11f : 0.075f;
        ApplyFlash(1f, currentFlashColor);

        // 04. Directional micro-knockback recoil!
        if (Mathf.Abs(hitDirX) > 0.01f && knockbackDuration > 0f)
        {
            float dist = isHeavy ? heavyKnockback : lightKnockback;
            knockbackVelocityX = Mathf.Sign(hitDirX) * (dist * 2f / knockbackDuration);
            knockbackRemaining = knockbackDuration;
        }

        // 05 & 06. Sparks + Floating Damage Number + Layered Impact SFX!
        Vector3 fxPos = hitPoint ?? (transform.position + new Vector3(0f, 0.9f, 0f));
        CombatHitFeel.SpawnHitSparks(fxPos, hitDirX, isHeavy);
        CombatHitFeel.SpawnDamageNumber(fxPos, finalDamage, isHeavy, staggerBonus);
        CombatHitFeel.PlayHitImpact(isHeavy);

        Damaged?.Invoke(finalDamage, isHeavy);

        if (CurrentHealth <= 0f)
        {
            Die();
            return;
        }

        if (!IsStaggered && postureDamage > 0f)
        {
            CurrentPosture = Mathf.Max(0f, CurrentPosture - postureDamage);
            if (CurrentPosture <= 0f)
                TriggerStagger();
        }
    }

    void TriggerStagger()
    {
        IsStaggered = true;
        staggerRemaining = staggerDuration;
        if (bossAI != null) bossAI.EnterStagger(staggerDuration);

        CombatHitFeel.HitStop(0.11f);
        CombatHitFeel.PlayStaggerBreak();

        if (cameraShake == null) cameraShake = FindFirstObjectByType<CameraShake>();
        if (cameraShake != null) cameraShake.Shake(0.24f, 0.24f);

        UnityEngine.Debug.Log("[LuBu] 架势条已破！进入破防硬直（伤害提升）！");
        Staggered?.Invoke();
    }

    void Die()
    {
        if (IsDead) return;
        IsDead = true;
        IsStaggered = false;
        CurrentHealth = 0f;
        CurrentPosture = 0f;

        if (bossAI != null) bossAI.OnBossDefeated();
        var dmg = GetComponent<LuBuAttackDamage>();
        if (dmg != null) dmg.enabled = false;
        var vfx = GetComponent<LuBuCombatVFX>();
        if (vfx != null) vfx.StopJumpTrail();

        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
            body.simulated = false;
        }

        if (cameraShake == null) cameraShake = FindFirstObjectByType<CameraShake>();
        if (cameraShake != null) cameraShake.Shake(0.35f, 0.30f);

        UnityEngine.Debug.Log("[LuBu] 吕布已被击败！按 R 重新挑战。");
        Defeated?.Invoke();
        StartCoroutine(DefeatFadeRoutine());
    }

    IEnumerator DefeatFadeRoutine()
    {
        // Brief dramatic defeat slow-mo.
        float prevScale = Time.timeScale;
        Time.timeScale = 0.25f;
        yield return new WaitForSecondsRealtime(0.45f);
        if (Time.timeScale > 0f) Time.timeScale = Mathf.Max(1f, prevScale);

        if (animator != null) animator.speed = 0f;

        // Fade Lu Bu out in dark crimson ink style.
        float elapsed = 0f;
        float fadeTime = 1.1f;
        while (elapsed < fadeTime && visual != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fadeTime);
            visual.color = Color.Lerp(new Color(0.85f, 0.12f, 0.12f, 1f), new Color(0.15f, 0.02f, 0.02f, 0f), t);
            yield return null;
        }
    }
}
