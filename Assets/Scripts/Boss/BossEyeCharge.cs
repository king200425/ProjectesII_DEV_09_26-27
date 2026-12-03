using UnityEngine;

public sealed class BossEyeCharge : MonoBehaviour
{
    const int Count = 18;
    readonly SpriteRenderer[] particles = new SpriteRenderer[Count];
    SpriteRenderer core;
    Sprite pixel;
    Sprite[] frames;

    public void Initialize(Sprite[] animationFrames, Material material, int sortingLayer, int order)
    {
        frames = animationFrames;
        pixel = Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.one*.5f,1);
        core = Create("ChargeCore",sortingLayer,order+1);
        core.sharedMaterial = material;
        for (int i = 0; i < Count; i++)
        { particles[i] = Create("ConvergingPixel",sortingLayer,order); particles[i].sprite = pixel; particles[i].sharedMaterial = material; }
    }
    SpriteRenderer Create(string objectName,int layer,int order)
    {
        var child = new GameObject(objectName);
        child.transform.SetParent(transform,false);
        var renderer = child.AddComponent<SpriteRenderer>();
        renderer.sortingLayerID = layer; renderer.sortingOrder = order;
        return renderer;
    }
    public void Show(Vector3 position, float progress, float clock)
    {
        transform.position = position;
        if (frames != null && frames.Length > 0) core.sprite = frames[(int)(clock*18) % frames.Length];
        core.transform.localScale = Vector3.one * Mathf.Lerp(.15f,1.35f,progress);
        core.color = new Color(1,1,1,Mathf.Lerp(.3f,1,progress));
        for (int i = 0; i < Count; i++)
        {
            float cycle = Mathf.Repeat(clock*1.9f + i/(float)Count,1);
            float angle = i*2.399963f + clock*.35f;
            float radius = Mathf.Lerp(1.05f,.05f,cycle);
            var particle = particles[i];
            particle.transform.localPosition = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*radius;
            particle.transform.localScale = Vector3.one * Mathf.Lerp(.018f,.035f,cycle);
            particle.color = new Color(1,Mathf.Lerp(.15f,.8f,cycle),.45f,
                Mathf.Sin(cycle*Mathf.PI)*Mathf.Lerp(.35f,1,progress));
        }
    }
    void OnDestroy() { if (pixel != null) Destroy(pixel); }
}
