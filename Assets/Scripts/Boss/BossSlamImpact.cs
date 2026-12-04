using UnityEngine;

public sealed class BossSlamImpact : MonoBehaviour
{
    ParticleSystem particles;
    AudioSource sound;
    float age,duration,pitch;
    bool paused;
    public static void Spawn(Vector2 position,SpriteRenderer source,Material material,AudioClip clip,bool heavy,bool playSound=true)
    {
        var root=new GameObject("BossGroundImpact");root.transform.position=position;
        var effect=root.AddComponent<BossSlamImpact>();effect.Build(source,material,playSound?clip:null,heavy);
    }
    void Build(SpriteRenderer source,Material material,AudioClip clip,bool heavy)
    {
        particles=gameObject.AddComponent<ParticleSystem>();particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=particles.main;main.loop=false;main.playOnAwake=false;main.duration=.6f;
        main.simulationSpace=ParticleSystemSimulationSpace.World;main.startLifetime=new ParticleSystem.MinMaxCurve(.25f,.6f);
        main.startSize=new ParticleSystem.MinMaxCurve(.035f,.09f);main.gravityModifier=.6f;main.maxParticles=64;
        main.startColor=new ParticleSystem.MinMaxGradient(new Color(1,.15f,.35f),new Color(1,.75f,.5f));
        var emission=particles.emission;emission.rateOverTime=0;var shape=particles.shape;shape.enabled=false;
        var fade=particles.colorOverLifetime;fade.enabled=true;
        var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(1,.16f,.3f),1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});fade.color=gradient;
        var size=particles.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,0));
        var renderer=particles.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;
        renderer.sortingLayerID=source.sortingLayerID;renderer.sortingOrder=source.sortingOrder+6;
        particles.Play();int count=heavy?40:24;
        for(int i=0;i<count;i++)
        {
            float angle=(.12f+i/(float)(count-1)*.76f)*Mathf.PI;
            var particle=new ParticleSystem.EmitParams {position=transform.position+Vector3.up*.04f,
                velocity=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*(2+(i%5)*.8f)*(heavy?1.2f:1)};
            particles.Emit(particle,1);
        }
        pitch=heavy?.7f:.9f;duration=Mathf.Max(.8f,clip!=null?clip.length/pitch+.1f:0);
        if(clip!=null)
        {
            sound=gameObject.AddComponent<AudioSource>();sound.clip=clip;sound.playOnAwake=false;sound.volume=heavy?.45f:.3f;
            sound.pitch=pitch*TimeSlow.WorldScale;sound.spatialBlend=0;sound.Play();
        }
    }
    void Update()
    {
        if(Time.timeScale<=0){if(!paused&&sound!=null)sound.Pause();paused=true;return;}
        if(paused){if(sound!=null)sound.UnPause();paused=false;}
        float delta=Time.deltaTime*TimeSlow.WorldScale;age+=delta;
        var main=particles.main;main.simulationSpeed=TimeSlow.WorldScale;
        if(sound!=null)sound.pitch=pitch*TimeSlow.WorldScale;
        if(age>=duration)Destroy(gameObject);
    }
}
