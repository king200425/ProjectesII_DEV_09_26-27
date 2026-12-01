using UnityEngine;

public static class SkillUnlockState
{
    private const string EchoKey = "Skill_Echo_Unlocked";
    private const string QKey = "Skill_Q_Unlocked";

    public static bool EchoUnlocked
    {
        get { return PlayerPrefs.GetInt(EchoKey, 0) == 1; }
    }

    public static void SetEchoUnlocked(bool unlocked)
    {
        PlayerPrefs.SetInt(EchoKey, unlocked ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static bool QUnlocked
    {
        get { return PlayerPrefs.GetInt(QKey, 0) == 1; }
    }

    public static void SetQUnlocked(bool unlocked)
    {
        PlayerPrefs.SetInt(QKey, unlocked ? 1 : 0);
        PlayerPrefs.Save();
    }
}
