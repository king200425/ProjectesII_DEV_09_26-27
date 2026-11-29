using UnityEngine;
using UnityEngine.Events;

public class TimedSwitchGroup : MonoBehaviour
{
    public TimedShootingSwitch[] switches;
    public CollapseBridge bridge;
    [Min(0.05f)] public float windowSeconds = 0.5f;
    public UnityEvent onActivated = new UnityEvent();

    public bool IsActivated { get; private set; }
    public int LitCount { get; private set; }
    public float RemainingSeconds => startedAt < 0f || IsActivated ? 0f : Mathf.Max(0f, windowSeconds - (Time.time - startedAt));
    private float startedAt = -1f;

    void Awake()
    {
        if (switches == null) return;
        foreach (var target in switches)
            if (target != null) target.group = this;
    }

    void Start()
    {
        if (bridge != null) bridge.gameObject.SetActive(IsActivated);
    }

    public bool RegisterHit(TimedShootingSwitch target)
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f || IsActivated || switches == null ||
            System.Array.IndexOf(switches, target) < 0) return false;

        // The first distinct hit starts one shared deadline. Repeated hits cannot extend it.
        if (startedAt >= 0f && Time.time - startedAt > windowSeconds) ResetAttempt();
        if (target.IsLit) return false;
        if (startedAt < 0f) startedAt = Time.time;
        target.SetLit(true);
        LitCount++;
        foreach (var item in switches)
            if (item == null || !item.IsLit) return true;

        IsActivated = true;
        if (bridge != null) bridge.gameObject.SetActive(true);
        foreach (var item in switches) item.SetLit(true);
        onActivated.Invoke();
        return true;
    }

    void Update()
    {
        if (!IsActivated && startedAt >= 0f && Time.time - startedAt > windowSeconds)
            ResetAttempt();
    }

    public void ResetAttempt()
    {
        if (IsActivated) return;
        startedAt = -1f;
        LitCount = 0;
        if (switches == null) return;
        foreach (var item in switches)
            if (item != null) item.SetLit(false);
    }
}
