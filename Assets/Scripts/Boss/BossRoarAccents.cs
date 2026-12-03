using UnityEngine;

[RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
public sealed class BossRoarAccents : MonoBehaviour
{
    const int Count = 24;
    readonly Vector3[] vertices = new Vector3[Count*6];
    readonly Color[] colors = new Color[Count*6];
    Mesh mesh;
    MeshRenderer visual;
    public bool IsVisible => visual != null && visual.enabled;
    public int RayCount => Count;

    public void Initialize(Material material,int sortingLayer,int sortingOrder)
    {
        mesh = new Mesh { name = "BossRoarAccentLines" };
        mesh.MarkDynamic();
        var triangles = new int[Count*12];
        for (int i=0;i<Count;i++)
        {
            int v=i*6,t=i*12;
            triangles[t]=v;triangles[t+1]=v+2;triangles[t+2]=v+1;
            triangles[t+3]=v+1;triangles[t+4]=v+2;triangles[t+5]=v+3;
            triangles[t+6]=v+2;triangles[t+7]=v+4;triangles[t+8]=v+3;
            triangles[t+9]=v+3;triangles[t+10]=v+4;triangles[t+11]=v+5;
        }
        mesh.vertices=vertices;mesh.colors=colors;mesh.triangles=triangles;
        mesh.uv=new Vector2[vertices.Length];
        GetComponent<MeshFilter>().sharedMesh=mesh;
        visual=GetComponent<MeshRenderer>();visual.sharedMaterial=material;
        visual.sortingLayerID=sortingLayer;visual.sortingOrder=sortingOrder;visual.enabled=false;
    }
    public void Draw(float progress,float coreRadius,float opacity)
    {
        if (visual==null) return;
        visual.enabled=progress>=0&&progress<1;
        if (!visual.enabled) return;
        float envelope=Mathf.Clamp01(progress/.07f)*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((progress-.45f)/.55f)));
        float travel=1-Mathf.Pow(1-progress,3);
        float frame=Mathf.Floor(progress*12);
        for (int i=0;i<Count;i++)
        {
            float seed=Mathf.Repeat(Mathf.Sin(i*12.9898f)*43758.5453f,1);
            float angle=(i+(seed-.5f)*.5f)*Mathf.PI*2/Count;
            Vector3 direction=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0),side=new Vector3(-direction.y,direction.x,0);
            float inner=coreRadius+.4f+seed*.6f+travel*(1+seed*.8f);
            float outer=inner+1.6f+seed*3;
            float middle=Mathf.Lerp(inner,outer,.28f);
            float width=.006f+seed*.012f;
            float flicker=.9f+.1f*Mathf.Sin(frame*2+i*1.7f);
            float alpha=envelope*opacity*(.55f+seed*.45f)*flicker;
            int v=i*6;
            vertices[v]=direction*inner-side*.001f;vertices[v+1]=direction*inner+side*.001f;
            vertices[v+2]=direction*middle-side*width;vertices[v+3]=direction*middle+side*width;
            vertices[v+4]=direction*outer-side*width*2.2f;vertices[v+5]=direction*outer+side*width*2.2f;
            Color color=Color.Lerp(new Color(.6f,.5f,.56f),new Color(.9f,.75f,.8f),seed);
            color.a=0;colors[v]=color;colors[v+1]=color;
            color.a=alpha;colors[v+2]=color;colors[v+3]=color;
            color.a=alpha*.65f;colors[v+4]=color;colors[v+5]=color;
        }
        mesh.vertices=vertices;mesh.colors=colors;
        mesh.bounds=new Bounds(Vector3.zero,Vector3.one*28);
    }
    public void Hide() { if (visual!=null) visual.enabled=false; }
    void OnDestroy() { if (mesh!=null) Destroy(mesh); }
}
