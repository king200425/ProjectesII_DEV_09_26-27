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

    LuBuBossAI bossAI;
    SpriteRenderer visual;
    Animator animator;
    Rigidbody2D body;
    CameraShake cameraShake;

    Color baseColor = Color.white;
    float lastDamageTime = -10f;
    float staggerRemaining;
    float flashRemaining;
    Color currentFlashColor = Color.white;

    void Awake()
    {
        CurrentHealth = maxHealth;
        CurrentPosture = maxPosture;
        bossAI = GetComponent<LuBuBossAI>();
        visual = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        body = GetComponent<Rigidbody2D>();
        cameraShake = FindFirstObjectByType<CameraShake>();
        baseColor = Color.white;
        if (visual != null) visual.color = baseColor;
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

        // Handle brief hit-flash deterministically so visual.color can NEVER get stuck tinted!
        if (flashRemaining > 0f)
        {
            flashRemaining = Mathf.Max(0f, flashRemaining - Time.unscaledDeltaTime);
            if (visual != null)
                visual.color = flashRemaining > 0f ? currentFlashColor : baseColor;
        }

        if (Time.timeScale <= 0f) return;

        if (IsStaggered)
        {
            staggerRemaining -= Time.deltaTime;
            if (visual != null && flashRemaining <= 0f)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
                visual.color = Color.Lerp(baseColor, new Color(1f, 0.88f, 0.65f, 1f), pulse * 0.35f);
            }

            if (staggerRemaining <= 0f)
            {
                IsStaggered = false;
                CurrentPosture = maxPosture;
                if (visual != null) visual.color = baseColor;
                StaggerRecovered?.Invoke();
            }
            return;
        }

        // Ensure normal color when neither flashing nor staggered.
        if (visual != null && flashRemaining <= 0f && visual.color != baseColor)
            visual.color = baseColor;

        // Regenerate posture if not hit recently.
        if (CurrentPosture < maxPosture && Time.time - lastDamageTime >= postureRegenDelay)
        {
            CurrentPosture = Mathf.Min(maxPosture, CurrentPosture + postureRegenRate * Time.deltaTime);
        }
    }

    public void TakeDamage(float healthDamage, float postureDamage = 10f, bool isHeavy = false)
    {
        if (IsDead || healthDamage <= 0f) return;

        lastDamageTime = Time.time;
        float finalDamage = IsStaggered ? healthDamage * staggeredDamageMultiplier : healthDamage;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - finalDamage);

        // Brief crisp hit flash that always resets to pure white.
        currentFlashColor = isHeavy ? new Color(1f, 0.88f, 1f, 1f) : new Color(1f, 0.72f, 0.72f, 1f);
        flashRemaining = isHeavy ? 0.10f : 0.065f;
        if (visual != null) visual.color = currentFlashColor;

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

        if (cameraShake == null) cameraShake = FindFirstObjectByType<CameraShake>();
        if (cameraShake != null) cameraShake.Shake(0.22f, 0.22f);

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
