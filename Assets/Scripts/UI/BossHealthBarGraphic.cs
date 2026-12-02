using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class BossHealthBarGraphic : MaskableGraphic
{
    [Range(0,1)] public float healthFraction = 1;
    [Range(0,1)] public float delayedFraction = 1;
    public bool damageFlash;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        float radius = r.height*.5f;
        Rect shadow = r; shadow.y -= 2;
        Rounded(mesh,shadow,radius,new Color(0,0,0,.8f));
        if (damageFlash)
        {
            Rounded(mesh,Expand(r,5),radius+5,new Color(1,.08f,.08f,.14f));
            Rounded(mesh,Expand(r,2),radius+2,new Color(1,.12f,.1f,.32f));
        }
        Rounded(mesh,r,radius,damageFlash ? new Color(1,.19f,.17f) : new Color(.57f,.59f,.61f));
        Rect track = Expand(r,-1.7f);
        Rounded(mesh,track,Mathf.Max(0,radius-1.7f),new Color(.095f,.095f,.105f));
        Rect fill = Expand(r,-3);
        float width = fill.width;
        Rect trail = fill; trail.width = width*Mathf.Clamp01(delayedFraction);
        Rounded(mesh,trail,Mathf.Min(4,trail.width*.5f),new Color(.67f,.025f,.035f));
        fill.width = width*Mathf.Clamp01(healthFraction);
        Rounded(mesh,fill,Mathf.Min(4,fill.width*.5f),damageFlash ? new Color(1,.32f,.22f) : new Color(.93f,.39f,.24f));
        Rect shine = fill; shine.yMin = Mathf.Lerp(fill.yMin,fill.yMax,.64f);
        Rounded(mesh,shine,Mathf.Min(2,shine.width*.5f),new Color(1,.68f,.44f,.65f));
    }
    static Rect Expand(Rect r,float amount) => new Rect(r.x-amount,r.y-amount,r.width+amount*2,r.height+amount*2);
    static void Rounded(VertexHelper mesh,Rect rect,float radius,Color tint)
    {
        if (rect.width <= .01f || rect.height <= .01f) return;
        if (QualitySettings.activeColorSpace == ColorSpace.Linear) tint = tint.linear;
        radius = Mathf.Clamp(radius,0,Mathf.Min(rect.width,rect.height)*.5f);
        int start = mesh.currentVertCount;
        mesh.AddVert(rect.center,tint,Vector2.zero);
        int count = 0;
        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 center = new Vector2(corner==0||corner==3 ? rect.xMax-radius : rect.xMin+radius,
                corner<2 ? rect.yMax-radius : rect.yMin+radius);
            for (int i=0;i<=6;i++)
            {
                float angle = (corner*90+i*15)*Mathf.Deg2Rad;
                Vector2 p = center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                mesh.AddVert(p,tint,Vector2.zero); count++;
            }
        }
        for (int i=0;i<count;i++) mesh.AddTriangle(start,start+1+i,start+1+(i+1)%count);
    }
}
