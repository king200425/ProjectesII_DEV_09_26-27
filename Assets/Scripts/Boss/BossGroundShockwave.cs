using UnityEngine;

[RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
public sealed class BossGroundShockwave : MonoBehaviour
{
    public Material material;
    [Min(.1f)] public float speed = 9f;
    [Min(.1f)] public float lifetime = 3f;
    [Min(.1f)] public float width = .72f;
    [Min(.1f)] public float height = .62f;
    public LayerMask groundLayers = 1 << 3;
    public BossPhaseController Owner { get; private set; }
    public float Direction { get; private set; }
    readonly RaycastHit2D[] floorHits = new RaycastHit2D[16];
    readonly RaycastHit2D[] playerHits = new RaycastHit2D[32];
    readonly Collider2D[] blockers = new Collider2D[8];
    Mesh mesh;
    float age;
    Vector3 baseScale;

    void Awake()
    {
        mesh=new Mesh {name="GroundEnergyCrest"};
        var points=new Vector3[]
        {
            new Vector3(-.85f,0),new Vector3(-.55f,.08f),new Vector3(-.3f,.23f),new Vector3(-.12f,.46f),
            new Vector3(.02f,.83f),new Vector3(.12f,.57f),new Vector3(.18f,.32f),new Vector3(.28f,0),
            new Vector3(-.58f,0),new Vector3(-.2f,.17f),new Vector3(.04f,.59f),new Vector3(.13f,0)
        };
        mesh.vertices=points;
        mesh.triangles=new[]{0,1,7,1,2,7,2,3,7,3,4,7,4,5,7,5,6,7,8,9,11,9,10,11};
        var colors=new Color[points.Length];for(int i=0;i<8;i++)colors[i]=new Color(1,.08f,.32f,.85f);
        for(int i=8;i<12;i++)colors[i]=new Color(1,.78f,.85f,.95f);
        mesh.colors=colors;mesh.uv=new Vector2[points.Length];mesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh=mesh;
        GetComponent<MeshRenderer>().sharedMaterial=material;
    }
    public void Launch(Vector2 floorPoint,float direction,BossPhaseController owner)
    {
        Owner=owner;Direction=direction>=0?1:-1;
        transform.position=new Vector3(floorPoint.x,floorPoint.y+.025f,0);
        baseScale=new Vector3(width*Direction,height,1);transform.localScale=baseScale;
        var renderer=GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
        if(owner!=null&&owner.bodyRenderer!=null)
        {renderer.sortingLayerID=owner.bodyRenderer.sortingLayerID;renderer.sortingOrder=owner.bodyRenderer.sortingOrder+5;}
    }
    void Update()
    {
        if(Owner!=null&&(Owner.IsDead||Owner.CurrentPhase!=2||Owner.IsTransitioning)) { Destroy(gameObject);return; }
        float delta=Time.deltaTime*TimeSlow.WorldScale;if(delta<=0)return;
        age+=delta;if(age>=lifetime){Destroy(gameObject);return;}
        float step=speed*delta;Vector2 previous=transform.position;
        float nextX=previous.x+Direction*step;
        var groundFilter=new ContactFilter2D {useLayerMask=true,layerMask=groundLayers,useTriggers=false};
        int count=Physics2D.Raycast(new Vector2(nextX,previous.y+.8f),Vector2.down,groundFilter,floorHits,1.8f);
        float floor=float.NegativeInfinity;
        for(int i=0;i<count;i++)
        {
            var hit=floorHits[i];if(hit.collider==null||hit.normal.y<.6f||hit.point.y>previous.y+.45f)continue;
            if(Owner!=null&&hit.collider.transform.IsChildOf(Owner.transform))continue;
            floor=Mathf.Max(floor,hit.point.y);
        }
        if(float.IsNegativeInfinity(floor)){Destroy(gameObject);return;}
        int blocking=Physics2D.OverlapBox(new Vector2(nextX+Direction*width*.1f,floor+height*.48f),new Vector2(width*.35f,height*.6f),0,groundFilter,blockers);
        for(int i=0;i<blocking;i++)
        {
            if(blockers[i]==null||(Owner!=null&&blockers[i].transform.IsChildOf(Owner.transform)))continue;
            Destroy(gameObject);return;
        }
        if(HitPlayer(previous,step))return;
        transform.position=new Vector3(nextX,floor+.025f,0);
        transform.localScale=new Vector3(baseScale.x,baseScale.y*(.93f+Mathf.Sin(age*22)*.07f),1);
    }
    bool HitPlayer(Vector2 previous,float distance)
    {
        var filter=new ContactFilter2D {useTriggers=true};
        Vector2 center=previous+Vector2.up*(height*.4f);
        int count=Physics2D.BoxCast(center,new Vector2(width*.7f,height*.75f),0,Vector2.right*Direction,filter,playerHits,distance);
        for(int i=0;i<count;i++)
        {
            var collider=playerHits[i].collider;if(collider==null)continue;
            var health=collider.GetComponentInParent<PlayerHealth>();if(health==null)continue;
            health.TakeDamage();Destroy(gameObject);return true;
        }
        return false;
    }
    void OnDestroy(){if(mesh!=null)Destroy(mesh);}
}
