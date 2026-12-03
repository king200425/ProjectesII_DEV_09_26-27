using UnityEngine;

[DisallowMultipleComponent]
public sealed class BossPhaseOneAttack : MonoBehaviour
{
    public BossPhaseController boss;
    public Transform eyeOrigin;
    public BossEnergyOrb projectilePrefab;
    public PlayerHealth target;
    [Header("Charged pair")]
    [Min(.1f)] public float chargeSeconds = 1f;
    [Min(.1f)] public float shotInterval = 1f;
    [Min(.1f)] public float burstRecovery = .5f;
    [Min(.1f)] public float projectileSpeed = 8f;
    [Min(0)] public float aimLockSeconds = .2f;
    [Header("Handless phase pressure")]
    [Min(.1f)] public float tripleShotInterval = .55f;
    [Min(.1f)] public float finalShotInterval = .35f;
    [Min(.1f)] public float finalBurstRecovery = .35f;
    [Range(3,4)] public int finalVolleyCount = 4;
    [Range(5,60)] public float volleyAngleStep = 24f;
    [Header("Stationary hover")]
    [Min(0)] public float hoverHeight = .12f;
    [Min(0)] public float hoverFrequency = .3f;
    public bool IsCharging => charge != null;
    public float ChargeProgress { get; private set; }
    int PhaseOneDamageBudget => boss == null ? 1 : Mathf.Max(1,boss.maxHealth-Mathf.FloorToInt(boss.maxHealth*boss.phaseTwoAt));
    public float PhaseOneProgress => boss == null ? 0 : Mathf.Clamp01((boss.maxHealth-boss.CurrentHealth)/(float)PhaseOneDamageBudget);
    public int CurrentPressureTier => boss == null ? 0 : Mathf.Clamp((boss.maxHealth-boss.CurrentHealth)*3/PhaseOneDamageBudget,0,2);
    public bool IsVolley => volley;
    public event System.Action<BossEnergyOrb> Fired;
    Transform visual;
    Vector3 rest;
    BossEyeCharge charge;
    float clock, timer, chargeClock;
    int shots, activeTier;
    bool running, aimLocked, volley, nextVolley;
    Vector2 lockedDirection;

    void Awake()
    {
        if (boss == null) boss = GetComponent<BossPhaseController>();
        visual = boss != null && boss.bodyRenderer != null ? boss.bodyRenderer.transform : null;
        if (visual != null) rest = visual.localPosition;
        timer = burstRecovery;
    }
    void Update()
    {
        if (boss == null || boss.IsDead || boss.IsTransitioning || boss.CurrentPhase != 1)
        {
            CancelCharge();
            shots = 0;
            nextVolley = false;
            timer = burstRecovery;
            if (running && boss != null && !boss.IsDead && visual != null) visual.localPosition = rest;
            running = false;
            return;
        }
        float delta = Time.deltaTime * TimeSlow.WorldScale;
        if (delta <= 0) return;
        running = true;
        clock += delta;
        if (visual != null) visual.localPosition = rest + Vector3.up*(Mathf.Sin(clock*hoverFrequency*Mathf.PI*2)*hoverHeight);
        if (target == null) target = FindFirstObjectByType<PlayerHealth>();
        var targetBody = target != null ? target.GetComponent<Rigidbody2D>() : null;
        if (target == null || !target.isActiveAndEnabled || (targetBody != null && !targetBody.simulated) || eyeOrigin == null || projectilePrefab == null)
        { CancelCharge(); shots = 0; nextVolley = false; timer = burstRecovery; return; }
        if (charge == null)
        {
            timer -= delta;
            if (timer > 0) return;
            if (shots == 0)
            {
                activeTier = CurrentPressureTier;
                volley = activeTier == 2 && nextVolley;
                nextVolley = activeTier == 2 && !nextVolley;
            }
            charge = new GameObject("EyeCharge").AddComponent<BossEyeCharge>();
            charge.Initialize(projectilePrefab.frames,projectilePrefab.GetComponent<SpriteRenderer>().sharedMaterial,boss.bodyRenderer.sortingLayerID,boss.bodyRenderer.sortingOrder+3);
            chargeClock = 0; aimLocked = false;
        }
        float duration = Mathf.Max(.1f,shots == 0 ? chargeSeconds : activeTier == 0 ? shotInterval : activeTier == 1 ? tripleShotInterval : finalShotInterval);
        chargeClock += delta;
        ChargeProgress = Mathf.Clamp01(chargeClock/duration);
        if (!aimLocked)
        {
            lockedDirection = (Vector2)(target.transform.position-eyeOrigin.position);
            if (chargeClock >= duration-Mathf.Min(aimLockSeconds,duration)) aimLocked = true;
        }
        charge.Show(eyeOrigin.position,ChargeProgress,chargeClock);
        if (chargeClock < duration) return;
        int count = volley ? Mathf.Clamp(finalVolleyCount,3,4) : 1;
        for (int i = 0; i < count; i++)
        {
            float angle = (i-(count-1)*.5f)*Mathf.Clamp(volleyAngleStep,5,60);
            Vector2 direction = Quaternion.Euler(0,0,angle)*lockedDirection;
            var orb = Instantiate(projectilePrefab,eyeOrigin.position,Quaternion.identity);
            orb.speed = projectileSpeed;
            orb.Launch(direction,transform);
            Fired?.Invoke(orb);
        }
        CancelCharge();
        shots++;
        int burstLength = volley ? 1 : activeTier == 0 ? 2 : 3;
        if (shots >= burstLength) { shots = 0; timer = activeTier == 2 ? finalBurstRecovery : burstRecovery; } else timer = 0;
    }
    void CancelCharge()
    {
        if (charge != null) { Destroy(charge.gameObject); charge = null; }
        ChargeProgress = 0;
    }
    void OnDisable()
    {
        CancelCharge();
        if (running && boss != null && !boss.IsDead && visual != null) visual.localPosition = rest;
        running = false; shots = 0; nextVolley = false; timer = burstRecovery;
    }
}
