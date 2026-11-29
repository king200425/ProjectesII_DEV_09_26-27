using UnityEngine;

public class LaserBlocker : MonoBehaviour
{
    public enum Kind { Normal, Echo, Door }

    public Kind kind = Kind.Normal;
}
