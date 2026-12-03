using UnityEngine;

public sealed class BossRoarDistortion : MonoBehaviour
{
    [Min(.1f)] public float protectedWorldRadius = 2.6f;
    [Range(0,.4f)] public float strength = .22f;
    public static BossRoarDistortion Active { get; private set; }
    public bool IsVisible { get; private set; }
    public float Progress { get; private set; }
    public void Draw(float progress)
    {
        Progress=progress;
        IsVisible=progress>=0&&progress<1;
        if(IsVisible) Active=this;
        else if(Active==this) Active=null;
    }
    public void Prepare(Camera camera,Material material)
    {
        Vector3 viewport=camera.WorldToViewportPoint(transform.position);
        float aspect=camera.aspect;
        float core=camera.orthographic?protectedWorldRadius/(camera.orthographicSize*2):.2f;
        material.SetVector("_BossRoarCenter",new Vector4(viewport.x,viewport.y,aspect,core));
        material.SetVector("_BossRoarPull",new Vector4(Progress,strength,0,0));
    }
    public void Hide() { IsVisible=false;if(Active==this)Active=null; }
    void OnDisable() { Hide(); }
}
