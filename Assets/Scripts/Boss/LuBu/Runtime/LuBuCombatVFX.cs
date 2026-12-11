using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Clean pixel-art-consistent VFX for Lu Bu:
/// - Crimson silhouette afterimages during jump leap/slam and attack lunges
/// - Subtle pixel dust & spark accents using LuBu_GoldPixelParticles
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class LuBuCombatVFX : MonoBehaviour
{
    [Header("Material (LuBu_GoldPixelParticles)")]
    public Material pixelParticleMaterial;

    [Header("Afterimages (残影)")]
    public bool enableJumpAfterimage = true;
    public bool enableLungeAfterimage = true;
    public Color jumpAfterimageColor = new Color(0.88f, 0.16f, 0.12f, 0.62f);
    public Color lungeAfterimageColor = new Color(0.85f, 0.18f, 0.12f, 0.45f);
    [Min(0.02f)] public float jumpAfterimageInterval = 0.045f;
    [Min(0.06f)] public float afterimageLifetime = 0.22f;

    [Header("Subtle Pixel Particles (像素粒子点缀)")]
    public bool enableLungeDust = true;
    public bool enableSlashSparks = true;
    public bool enableJumpTakeoffDust = true;
    public bool enableJumpLandingParticles = true;

    [Header("Particle Colors")]
    public Color crimsonSpark = new Color(0.95f, 0.20f, 0.14f, 1f);
    public Color goldSpark = new Color(1f, 0.78f, 0.26f, 1f);
    public Color dustColor = new Color(0.58f, 0.53f, 0.47f, 0.85f);
    public Color debrisColor = new Color(0.32f, 0.28f, 0.25f, 1f);

    [Header("Intensity")]
    [Range(0.25f, 2.5f)] public float particleScale = 0.85f;
    [Range(0, 20)] public int lungeDustCount = 5;
    [Range(0, 25)] public int slashSparkCount = 9;
    [Range(0, 25)] public int takeoffDustCount = 10;
    [Range(0, 35)] public int landingDustCount = 14;
    [Range(0, 35)] public int landingSparkCount = 12;

    sealed class GhostInstance
    {
        public GameObject go;
        public SpriteRenderer renderer;
        public Color baseColor;
        public float age;
        public float duration;
        public bool active;
    }

    SpriteRenderer bodyRenderer;
    ParticleSystem sparkSystem;
    ParticleSystem dustSystem;

    readonly List<GhostInstance> ghostPool = new List<GhostInstance>();

    bool jumpTrailActive;
    float afterimageTimer;

    float FacingSign
    {
        get
        {
            if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();
            float sign = bodyRenderer != null && bodyRenderer.flipX ? -1f : 1f;
            if (transform.lossyScale.x < 0f) sign = -sign;
            return sign;
        }
    }

    float SizeFactor => Mathf.Max(0.35f, Mathf.Abs(transform.lossyScale.x) / 3f) * particleScale;

    void Awake()
    {
        bodyRenderer = GetComponent<SpriteRenderer>();
        EnsureParticleSystems();
    }

    void EnsureParticleSystems()
    {
        if (pixelParticleMaterial == null)
        {
            var thirdFX = GetComponent<LuBuThirdAttackFX>();
            if (thirdFX != null && thirdFX.summonParticles != null)
            {
                var r = thirdFX.summonParticles.GetComponent<ParticleSystemRenderer>();
                if (r != null) pixelParticleMaterial = r.sharedMaterial;
            }
        }

        if (sparkSystem == null)
            sparkSystem = CreateEmitter("LuBuVFX_PixelSparks", gravityModifier: 0.55f, orderOffset: 3);
        if (dustSystem == null)
            dustSystem = CreateEmitter("LuBuVFX_PixelDust", gravityModifier: 0.95f, orderOffset: 1);
    }

    ParticleSystem CreateEmitter(string childName, float gravityModifier, int orderOffset)
    {
        Transform existing = transform.Find(childName);
        GameObject go = existing != null ? existing.gameObject : new GameObject(childName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.zero;

        var ps = go.GetComponent<ParticleSystem>();
        if (ps == null) ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravityModifier;
        main.maxParticles = 200;
        main.startLifetime = 0.35f;
        main.startSpeed = 0f;
        main.startSize = 0.06f;

        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.55f), new GradientAlphaKey(0f, 1f) }
        );
        colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        if (pixelParticleMaterial != null)
            renderer.sharedMaterial = pixelParticleMaterial;
        if (bodyRenderer != null)
        {
            renderer.sortingLayerID = bodyRenderer.sortingLayerID;
            renderer.sortingOrder = bodyRenderer.sortingOrder + orderOffset;
        }

        return ps;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        UpdateGhosts(dt);

        if (jumpTrailActive && enableJumpAfterimage)
        {
            afterimageTimer -= dt;
            if (afterimageTimer <= 0f)
            {
                afterimageTimer = jumpAfterimageInterval;
                SpawnAfterimage(jumpAfterimageColor, afterimageLifetime);
            }
        }
    }

    void UpdateGhosts(float dt)
    {
        for (int i = 0; i < ghostPool.Count; i++)
        {
            GhostInstance g = ghostPool[i];
            if (!g.active) continue;
            g.age += dt;
            float t = Mathf.Clamp01(g.age / Mathf.Max(0.01f, g.duration));
            Color c = g.baseColor;
            c.a = g.baseColor.a * (1f - t) * (1f - t);
            g.renderer.color = c;
            if (g.age >= g.duration)
            {
                g.active = false;
                g.go.SetActive(false);
            }
        }
    }

    void SpawnAfterimage(Color tint, float duration)
    {
        if (bodyRenderer == null || bodyRenderer.sprite == null) return;

        GhostInstance inst = null;
        for (int i = 0; i < ghostPool.Count; i++)
        {
            if (!ghostPool[i].active) { inst = ghostPool[i]; break; }
        }

        if (inst == null)
        {
            var go = new GameObject("LuBu_Afterimage");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerID = bodyRenderer.sortingLayerID;
            sr.sortingOrder = bodyRenderer.sortingOrder - 1;
            inst = new GhostInstance { go = go, renderer = sr };
            ghostPool.Add(inst);
        }

        inst.go.transform.SetPositionAndRotation(transform.position, transform.rotation);
        inst.go.transform.localScale = transform.lossyScale;
        inst.renderer.sprite = bodyRenderer.sprite;
        inst.renderer.flipX = bodyRenderer.flipX;
        inst.renderer.flipY = bodyRenderer.flipY;
        inst.renderer.color = tint;
        inst.baseColor = tint;
        inst.age = 0f;
        inst.duration = duration;
        inst.active = true;
        inst.go.SetActive(true);
    }

    /// <summary>Subtle dash afterimage + boot dust on attack lunges.</summary>
    public void PlayLunge()
    {
        if (!Application.isPlaying) return;
        EnsureParticleSystems();

        if (enableLungeAfterimage)
            SpawnAfterimage(lungeAfterimageColor, 0.16f);

        if (!enableLungeDust || dustSystem == null || lungeDustCount <= 0) return;

        float sign = FacingSign;
        float s = SizeFactor;
        Vector3 foot = transform.TransformPoint(new Vector3(-0.12f * sign, 0.03f, 0f));

        for (int i = 0; i < lungeDustCount; i++)
        {
            var emit = new ParticleSystem.EmitParams
            {
                position = foot + new Vector3(Random.Range(-0.10f, 0.10f) * s, Random.Range(0f, 0.06f) * s, 0f),
                velocity = new Vector3(
                    -sign * Random.Range(0.8f, 2.2f) * s,
                    Random.Range(0.4f, 1.5f) * s,
                    0f),
                startLifetime = Random.Range(0.18f, 0.34f),
                startSize = Random.Range(0.055f, 0.10f) * s,
                startColor = Color.Lerp(dustColor, debrisColor, Random.Range(0f, 0.4f))
            };
            dustSystem.Emit(emit, 1);
        }
    }

    /// <summary>Crisp pixel sparks accenting strikes 1, 2, and 3.</summary>
    public void PlaySlashSparks(int strike)
    {
        if (!enableSlashSparks || !Application.isPlaying || slashSparkCount <= 0) return;
        EnsureParticleSystems();
        if (sparkSystem == null) return;

        float sign = FacingSign;
        float s = SizeFactor;
        int count = strike == 3 ? Mathf.RoundToInt(slashSparkCount * 1.4f) : slashSparkCount;

        Vector3 localOrigin = strike == 1
            ? new Vector3(0.44f * sign, 0.32f, 0f)
            : strike == 2
                ? new Vector3(0.48f * sign, 0.26f, 0f)
                : new Vector3(0.72f * sign, 0.06f, 0f);
        Vector3 origin = transform.TransformPoint(localOrigin);

        for (int i = 0; i < count; i++)
        {
            Vector3 vel = strike == 3
                ? new Vector3(Random.Range(-3.2f, 3.2f) * s + sign * 1.2f * s, Random.Range(1.4f, 4.4f) * s, 0f)
                : new Vector3(
                    sign * Random.Range(1.8f, 4.6f) * s,
                    (strike == 1 ? Random.Range(0.2f, 2.0f) : Random.Range(-1.4f, 1.2f)) * s,
                    0f);

            var emit = new ParticleSystem.EmitParams
            {
                position = origin + new Vector3(Random.Range(-0.18f, 0.22f) * s, Random.Range(-0.16f, 0.18f) * s, 0f),
                velocity = vel,
                startLifetime = Random.Range(0.16f, 0.32f),
                startSize = Random.Range(0.045f, 0.085f) * s,
                startColor = Random.value < 0.55f ? crimsonSpark : goldSpark
            };
            sparkSystem.Emit(emit, 1);
        }
    }

    /// <summary>Starts jump afterimages and emits takeoff dust.</summary>
    public void PlayJumpTakeoff()
    {
        if (!Application.isPlaying) return;
        EnsureParticleSystems();

        jumpTrailActive = enableJumpAfterimage;
        afterimageTimer = 0f;

        if (!enableJumpTakeoffDust || dustSystem == null || takeoffDustCount <= 0) return;

        float s = SizeFactor;
        Vector3 foot = transform.TransformPoint(new Vector3(0f, 0.03f, 0f));
        for (int i = 0; i < takeoffDustCount; i++)
        {
            float side = (i % 2 == 0) ? 1f : -1f;
            var emit = new ParticleSystem.EmitParams
            {
                position = foot + new Vector3(side * Random.Range(0.04f, 0.28f) * s, Random.Range(0f, 0.06f) * s, 0f),
                velocity = new Vector3(side * Random.Range(1.4f, 3.4f) * s, Random.Range(0.5f, 1.8f) * s, 0f),
                startLifetime = Random.Range(0.20f, 0.40f),
                startSize = Random.Range(0.06f, 0.11f) * s,
                startColor = Color.Lerp(dustColor, debrisColor, Random.Range(0f, 0.4f))
            };
            dustSystem.Emit(emit, 1);
        }
    }

    /// <summary>Stops jump afterimages and emits subtle pixel landing debris & sparks.</summary>
    public void PlayJumpLanding()
    {
        jumpTrailActive = false;
        if (!enableJumpLandingParticles || !Application.isPlaying) return;
        EnsureParticleSystems();

        float s = SizeFactor;
        Vector3 foot = transform.TransformPoint(new Vector3(0f, 0.04f, 0f));

        if (dustSystem != null && landingDustCount > 0)
        {
            for (int i = 0; i < landingDustCount; i++)
            {
                float side = (i % 2 == 0) ? 1f : -1f;
                bool isDebris = i % 3 == 0;
                var emit = new ParticleSystem.EmitParams
                {
                    position = foot + new Vector3(side * Random.Range(0.05f, 0.42f) * s, Random.Range(0f, 0.08f) * s, 0f),
                    velocity = new Vector3(
                        side * Random.Range(1.8f, 4.8f) * s,
                        Random.Range(isDebris ? 2.0f : 0.6f, isDebris ? 4.4f : 2.2f) * s,
                        0f),
                    startLifetime = Random.Range(0.24f, 0.48f),
                    startSize = Random.Range(0.06f, 0.12f) * s,
                    startColor = isDebris ? debrisColor : dustColor
                };
                dustSystem.Emit(emit, 1);
            }
        }

        if (sparkSystem != null && landingSparkCount > 0)
        {
            for (int i = 0; i < landingSparkCount; i++)
            {
                float side = (i % 2 == 0) ? 1f : -1f;
                var emit = new ParticleSystem.EmitParams
                {
                    position = foot + new Vector3(side * Random.Range(0.04f, 0.48f) * s, Random.Range(0f, 0.12f) * s, 0f),
                    velocity = new Vector3(
                        side * Random.Range(1.4f, 4.2f) * s,
                        Random.Range(1.4f, 4.4f) * s,
                        0f),
                    startLifetime = Random.Range(0.16f, 0.34f),
                    startSize = Random.Range(0.045f, 0.09f) * s,
                    startColor = Random.value < 0.5f ? crimsonSpark : goldSpark
                };
                sparkSystem.Emit(emit, 1);
            }
        }
    }

    public void StopJumpTrail()
    {
        jumpTrailActive = false;
    }

    void OnDisable()
    {
        jumpTrailActive = false;
    }

    void OnDestroy()
    {
        for (int i = 0; i < ghostPool.Count; i++)
            if (ghostPool[i].go != null) Destroy(ghostPool[i].go);
    }
}
