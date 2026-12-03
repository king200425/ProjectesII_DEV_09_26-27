using UnityEngine;

public sealed class BossEnergyImpact : MonoBehaviour
{
    const int RingCount = 96, SparkCount = 18, CloudCount = 8;
    readonly SpriteRenderer[] ring = new SpriteRenderer[RingCount];
    readonly SpriteRenderer[] sparks = new SpriteRenderer[SparkCount];
    readonly SpriteRenderer[] clouds = new SpriteRenderer[CloudCount];
    readonly SpriteRenderer[] flash = new SpriteRenderer[3];
    Sprite pixel;
    SpriteRenderer energy;
    Sprite energySprite;
    Sprite[] energyFrames;
    Vector3 energyScale;
    Material material;
    int sortingLayer, sortingOrder;
    float age, duration, size;
    public float Progress => Mathf.Clamp01(age / duration);

    public static BossEnergyImpact Spawn(Vector3 position, SpriteRenderer source, float size, float duration, Sprite[] frames)
    {
        var effect = new GameObject("CrimsonEnergyExplosion").AddComponent<BossEnergyImpact>();
        effect.transform.position = position;
        effect.size = Mathf.Max(.1f,size);
        effect.duration = Mathf.Max(.1f,duration);
        effect.material = source.sharedMaterial;
        effect.sortingLayer = source.sortingLayerID;
        effect.sortingOrder = source.sortingOrder + 1;
        effect.energySprite = source.sprite;
        effect.energyFrames = frames;
        effect.energyScale = source.transform.lossyScale;
        effect.Initialize();
        effect.Draw(0);
        return effect;
    }
    void Initialize()
    {
        pixel = Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.one*.5f,1);
        energy=Create("BurstCore",0);energy.sprite=energySprite;
        for (int i=0;i<CloudCount;i++) { clouds[i]=Create("EnergyCloud",0);clouds[i].sprite=energySprite; }
        for (int i=0;i<RingCount;i++) ring[i]=Create("ShockwavePixel",1);
        for (int i=0;i<SparkCount;i++) sparks[i]=Create("EnergySpark",2);
        for (int i=0;i<flash.Length;i++) flash[i]=Create("ImpactFlash",3);
    }
    SpriteRenderer Create(string objectName,int order)
    {
        var child = new GameObject(objectName);
        child.transform.SetParent(transform,false);
        var renderer = child.AddComponent<SpriteRenderer>();
        renderer.sprite=pixel;renderer.sharedMaterial=material;
        renderer.sortingLayerID=sortingLayer;renderer.sortingOrder=sortingOrder+order;
        return renderer;
    }
    void Update()
    {
        float delta=Time.deltaTime*TimeSlow.WorldScale;
        if (delta<=0) return;
        age+=delta;
        if(age>=duration) { Destroy(gameObject); return; }
        Draw(Progress);
    }
    Vector3 PixelPosition(Vector2 position)
    {
        float grid=size*.015f;
        return new Vector3(Mathf.Round(position.x/grid)*grid,Mathf.Round(position.y/grid)*grid,0);
    }
    static Vector2 Radial(float angle)=>new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
    static Color Fade(Color color,float alpha) { color.a=alpha;return color; }
    void Draw(float t)
    {
        Color pale=new Color(1,.82f,.9f),pink=new Color(1,.12f,.4f),red=new Color(.65f,.015f,.12f);
        if(energyFrames!=null&&energyFrames.Length>0)energy.sprite=energyFrames[(int)(t*energyFrames.Length)%energyFrames.Length];
        energy.transform.localScale=energyScale*Mathf.Lerp(1,1.35f,t);
        energy.color=Fade(Color.white,Mathf.Pow(1-t,2));
        float flashAlpha=1-Mathf.Clamp01(t/.2f);
        for(int i=0;i<flash.Length;i++)
        {
            flash[i].color=Fade(pale,flashAlpha);
            Vector2 dimensions=i==0?Vector2.one*.5f:i==1?new Vector2(.9f,.22f):new Vector2(.22f,.9f);
            Vector2 scale=dimensions*size*(1+t);
            flash[i].transform.localScale=new Vector3(scale.x,scale.y,1);
        }
        float wave=Mathf.Clamp01((t-.04f)/.8f);
        float radius=size*Mathf.Lerp(.16f,1.3f,1-(1-wave)*(1-wave));
        for(int i=0;i<RingCount;i++)
        {
            ring[i].transform.localPosition=PixelPosition(Radial(i*Mathf.PI*2/RingCount)*radius);
            ring[i].transform.localScale=Vector3.one*size*Mathf.Lerp(.08f,.025f,wave);
            ring[i].color=Fade(Color.Lerp(pale,pink,wave),1-wave);
        }
        for(int i=0;i<CloudCount;i++)
        {
            clouds[i].transform.localPosition=PixelPosition(Radial(i*Mathf.PI*2/CloudCount)*size*Mathf.Lerp(.08f,.48f,t));
            clouds[i].transform.localScale=Vector3.one*size*Mathf.Lerp(.65f,.18f,t);
            clouds[i].color=Fade(Color.Lerp(Color.white,red,t),Mathf.Pow(1-t,1.5f));
        }
        for(int i=0;i<SparkCount;i++)
        {
            Vector2 position=Radial(i*2.399963f)*size*(.15f+t*(1.25f+(i%3)*.28f));
            position.y-=size*t*t*.6f;
            sparks[i].transform.localPosition=PixelPosition(position);
            sparks[i].transform.localScale=Vector3.one*size*(.025f+(i%3)*.01f)*(1-t);
            sparks[i].color=Fade(Color.Lerp(pale,pink,Mathf.Clamp01(t*2)),1-t);
        }
    }
    void OnDestroy() { if(pixel!=null) Destroy(pixel); }
}
