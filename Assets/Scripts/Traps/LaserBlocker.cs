using UnityEngine;

public class LaserBlocker : MonoBehaviour
{
    public enum Kind { Normal, Echo, Door, EchoDoor }

    public Kind kind = Kind.Normal;
}
