using UnityEngine;

public class LevelSkillLock : MonoBehaviour
{
    void Awake()
    {
        SkillUnlockState.SetQUnlocked(false);
        SkillUnlockState.SetEchoUnlocked(false);
    }
}
