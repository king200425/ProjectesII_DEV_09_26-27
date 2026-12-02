using TMPro;
using UnityEngine;

public sealed class BossHealthBar : MonoBehaviour
{
    public BossPhaseController boss;
    public BossHealthBarGraphic bar;
    public TMP_Text title;
    public string bossName = "Reina de las Cenizas";
    [Min(.01f)] public float hitBlinkSeconds = .4f;
    [Min(.02f)] public float blinkPeriod = .22f;
    [Min(.01f)] public float redOnSeconds = .075f;
    [Min(0)] public float trailDelay = .22f;
    [Min(.01f)] public float trailSpeed = .8f;

    public bool IsFlashingRed => bar != null && bar.damageFlash;
    BossPhaseController subscribedBoss;
    float pulseClock, pulseRemaining, trailWait;

    void OnEnable() { if (Application.isPlaying) Bind(); }
    void Start()
    {
        Bind();
        if (title != null) title.text = bossName;
        if (bar != null && boss != null) bar.healthFraction = bar.delayedFraction = boss.HealthFraction;
    }
    void Bind()
    {
        if (boss == null) boss = GetComponentInParent<BossPhaseController>();
        if (subscribedBoss == boss) return;
        if (subscribedBoss != null) subscribedBoss.Damaged -= OnDamage;
        subscribedBoss = boss;
        if (subscribedBoss != null) subscribedBoss.Damaged += OnDamage;
    }
    void OnDisable()
    {
        if (subscribedBoss != null) subscribedBoss.Damaged -= OnDamage;
        subscribedBoss = null;
    }
    void OnDamage()
    {
        if (pulseRemaining <= 0) pulseClock = 0;
        pulseRemaining = hitBlinkSeconds;
        if (bar == null || boss == null) return;
        if (bar.delayedFraction <= bar.healthFraction+.0001f) trailWait = trailDelay;
        bar.delayedFraction = Mathf.Max(bar.delayedFraction,bar.healthFraction);
        bar.healthFraction = boss.HealthFraction;
        bar.SetVerticesDirty();
    }
    void Update()
    {
        if (boss == null || bar == null) return;
        float delta = Time.deltaTime;
        if (pulseRemaining > 0) pulseClock += delta;
        pulseRemaining = Mathf.Max(0,pulseRemaining-delta);
        bar.damageFlash = pulseRemaining > 0 && Mathf.Repeat(pulseClock,Mathf.Max(.02f,blinkPeriod)) < Mathf.Min(redOnSeconds,blinkPeriod*.8f);
        bar.healthFraction = boss.HealthFraction;
        trailWait = Mathf.Max(0,trailWait-delta);
        if (trailWait <= 0) bar.delayedFraction = Mathf.MoveTowards(bar.delayedFraction,bar.healthFraction,delta*trailSpeed);
        bar.delayedFraction = Mathf.Max(bar.delayedFraction,bar.healthFraction);
        bar.SetVerticesDirty();
    }
}
