using UnityEngine;

public class TimeSlow : MonoBehaviour
{
    [Header("Q 时间减速 · 能量")]
    [InspectorName("满能量持续秒数"), Min(0.1f)]
    public float duration = 4f;
    [InspectorName("世界速度倍率"), Range(0.001f, 1f)]
    public float slowMultiplier = 0.02f;
    [InspectorName("空能量回满秒数"), Min(0.1f)]
    public float rechargeDuration = 5f;
    [InspectorName("低能量提醒比例"), Range(0.01f, 0.9f)]
    public float lowEnergyThreshold = 0.25f;
    [InspectorName("需要先解锁 Q")]
    public bool requireQUnlock;

    public static float WorldScale { get; private set; } = 1f;
    public bool IsTimeSlowed { get; private set; }
    public float EnergyPercent => energy;
    public bool IsLowEnergy => energy <= lowEnergyThreshold;
    public bool IsRecoveringFromEmpty { get; private set; }
    public const float ExhaustionRecoveryThreshold = 1f / 3f;
    public float ActiveRemaining => energy * Mathf.Max(0.1f, duration);
    public bool CanActivate => isActiveAndEnabled && Time.timeScale > 0f && energy > 0f && !IsRecoveringFromEmpty &&
        (!requireQUnlock || SkillUnlockState.QUnlocked) &&
        (playerRecorder == null || (!playerRecorder.IsRecording && !playerRecorder.IsReplaying));

    private PlayerRecorder playerRecorder;
    private float energy = 1f;
    private bool isManualSlow;
    private float bonusSlowRemaining;
    private float bonusSlowScale = 1f;

    void Awake()
    {
        playerRecorder = GetComponent<PlayerRecorder>();
    }

    void Update()
    {
        if (Time.timeScale <= 0f)
            return;

        if (Input.GetKeyDown(KeyCode.Q))
            ToggleTimeSlow();

        if (bonusSlowRemaining > 0f)
        {
            bonusSlowRemaining = Mathf.Max(0f, bonusSlowRemaining - Time.unscaledDeltaTime);
            if (bonusSlowRemaining <= 0f)
                RefreshWorldScale();
        }

        if (isManualSlow)
        {
            energy = Mathf.Max(0f, energy - Time.deltaTime / Mathf.Max(0.1f, duration));
            if (energy <= 0f)
            {
                IsRecoveringFromEmpty = true;
                StopManualTimeSlow();
            }
        }
        else
        {
            energy = Mathf.Min(1f, energy + Time.deltaTime / Mathf.Max(0.1f, rechargeDuration));
            if (IsRecoveringFromEmpty && energy >= ExhaustionRecoveryThreshold)
                IsRecoveringFromEmpty = false;
        }
    }

    public bool ToggleTimeSlow()
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f)
            return false;

        // Closing Q is always allowed; the E interlock only prevents opening it.
        if (isManualSlow)
        {
            StopManualTimeSlow();
            return true;
        }

        if (!CanActivate)
            return false;

        isManualSlow = true;
        RefreshWorldScale();
        return true;
    }

    /// <summary>Triggers a free temporary time-slow domain (e.g. on Perfect Dodge) without draining Q energy.</summary>
    public void TriggerPerfectDodgeSlow(float scale, float durationSeconds)
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f || durationSeconds <= 0f)
            return;

        bonusSlowScale = Mathf.Clamp(scale, 0.01f, 1f);
        bonusSlowRemaining = Mathf.Max(bonusSlowRemaining, durationSeconds);
        RefreshWorldScale();
    }

    void StopManualTimeSlow()
    {
        isManualSlow = false;
        RefreshWorldScale();
    }

    public void StopTimeSlow()
    {
        isManualSlow = false;
        bonusSlowRemaining = 0f;
        RefreshWorldScale();
    }

    void RefreshWorldScale()
    {
        bool active = isManualSlow || bonusSlowRemaining > 0f;
        IsTimeSlowed = active;

        if (!active)
        {
            WorldScale = 1f;
            return;
        }

        float scale = 1f;
        if (isManualSlow) scale = Mathf.Min(scale, Mathf.Clamp(slowMultiplier, 0.001f, 1f));
        if (bonusSlowRemaining > 0f) scale = Mathf.Min(scale, bonusSlowScale);
        WorldScale = scale;
    }

    void OnDisable()
    {
        StopTimeSlow();
    }
}
