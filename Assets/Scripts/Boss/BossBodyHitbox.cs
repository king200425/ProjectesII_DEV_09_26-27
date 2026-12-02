using UnityEngine;

[DisallowMultipleComponent]
public sealed class BossBodyHitbox : MonoBehaviour
{
    public BossPhaseController boss;
    public bool CanReceiveHits => boss != null && boss.isActiveAndEnabled && !boss.IsInvulnerable;
    public bool TakeDamage(int amount) => boss != null && boss.TakeDamage(amount);
}
