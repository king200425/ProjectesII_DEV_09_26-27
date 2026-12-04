using UnityEngine;

[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
public sealed class BossFacingTarget : MonoBehaviour
{
    public BossPhaseController boss;
    public PlayerHealth target;
    [Min(0)] public float turnDeadZone = .4f;
    public bool artworkFacesRight = true;

    void Awake() { if (boss == null) boss = GetComponent<BossPhaseController>(); }
    void Update()
    {
        if (Time.timeScale <= 0 || boss == null || boss.IsDead || boss.IsTransitioning || boss.IsPhaseTwoAttacking || boss.bodyRenderer == null) return;
        if (target == null) target = FindFirstObjectByType<PlayerHealth>();
        if (target == null || !target.isActiveAndEnabled) return;
        Transform visual = boss.bodyRenderer.transform;
        float offset = target.transform.position.x-visual.position.x;
        if (Mathf.Abs(offset) <= turnDeadZone) return;
        Vector3 scale = visual.localScale;
        scale.x = Mathf.Abs(scale.x) * ((offset > 0) == artworkFacesRight ? 1 : -1);
        visual.localScale = scale;
    }
}
