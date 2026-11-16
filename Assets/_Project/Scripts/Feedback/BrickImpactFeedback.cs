using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Improvement 1: Brick Impact Effect (Particle Burst + Brick Ghost Pop/Shrink).
/// Subscribes to GameEvents.BrickDestroyed and spawns a color-matched particle burst
/// along with a brief elastic brick-ghost pop at the destroyed brick's position.
/// Uses object pooling so repeated rapid hits finish cleanly without hierarchy pile-up.
/// </summary>
public class BrickImpactFeedback : MonoBehaviour
{
    [Header("Particle Burst Settings")]
    [Tooltip("Number of particles emitted per brick break. Tuned down from 32 to 18 after playtesting to keep rapid hits readable.")]
    [Range(5, 50)]
    [SerializeField] private int particlesPerBurst = 18;

    [Tooltip("Lifetime of each emitted particle in seconds.")]
    [Range(0.15f, 1.2f)]
    [SerializeField] private float particleLifetime = 0.42f;

    [Tooltip("Minimum initial speed of brick shards.")]
    [SerializeField] private float minSpeed = 2.4f;

    [Tooltip("Maximum initial speed of brick shards.")]
    [SerializeField] private float maxSpeed = 6.2f;

    [Tooltip("Base size of each particle shard.")]
    [SerializeField] private float particleSize = 0.22f;

    [Tooltip("Gravity multiplier for a playful bouncy arc on the particles.")]
    [SerializeField] private float gravityModifier = 1.15f;

    [Header("Complementary Brick Disappearance Pop")]
    [Tooltip("Spawns a brief expanding/shrinking visual ghost at the brick center so destruction is clear even with audio muted.")]
    [SerializeField] private bool enableBrickGhostPop = true;

    [Tooltip("Peak scale multiplier during the initial pop before shrinking to zero.")]
    [SerializeField] private float ghostExpandScale = 1.18f;

    [Tooltip("Total duration of the brick ghost pop-and-shrink animation in seconds.")]
    [SerializeField] private float ghostDuration = 0.16f;

    [Header("Pooling")]
    [SerializeField] private int initialPoolSize = 10;

    private readonly List<ParticleSystem> particlePool = new List<ParticleSystem>();
    private readonly List<ActiveGhost> activeGhosts = new List<ActiveGhost>();
    private readonly Stack<SpriteRenderer> ghostPool = new Stack<SpriteRenderer>();

    private Material sharedParticleMaterial;
    private Sprite sharedSquareSprite;
    private Transform poolRoot;

    private struct ActiveGhost
    {
        public SpriteRenderer Renderer;
        public Vector3 BaseScale;
        public Color BaseColor;
        public float Elapsed;
        public float Duration;
    }

    private void Awake()
    {
        EnsureResources();
        PrewarmPools();
    }

    private void OnEnable()
    {
        GameEvents.BrickDestroyed += OnBrickDestroyed;
    }

    private void OnDisable()
    {
        GameEvents.BrickDestroyed -= OnBrickDestroyed;

        // Cleanly reset any active ghosts if disabled mid-play
        for (int i = activeGhosts.Count - 1; i >= 0; i--)
        {
            if (activeGhosts[i].Renderer != null)
            {
                activeGhosts[i].Renderer.gameObject.SetActive(false);
                ghostPool.Push(activeGhosts[i].Renderer);
            }
        }
        activeGhosts.Clear();
    }

    private void Update()
    {
        if (activeGhosts.Count == 0) return;

        float dt = Time.deltaTime;
        for (int i = activeGhosts.Count - 1; i >= 0; i--)
        {
            ActiveGhost ghost = activeGhosts[i];
            if (ghost.Renderer == null)
            {
                activeGhosts.RemoveAt(i);
                continue;
            }

            ghost.Elapsed += dt;
            float t = Mathf.Clamp01(ghost.Elapsed / Mathf.Max(0.01f, ghost.Duration));

            // First 25%: quick pop outward to ghostExpandScale; remaining 75%: smooth shrink to 0
            float scaleFactor;
            if (t < 0.25f)
            {
                float popT = t / 0.25f;
                scaleFactor = Mathf.Lerp(1f, ghostExpandScale, 1f - (1f - popT) * (1f - popT));
            }
            else
            {
                float shrinkT = (t - 0.25f) / 0.75f;
                scaleFactor = Mathf.Lerp(ghostExpandScale, 0f, shrinkT * shrinkT);
            }

            ghost.Renderer.transform.localScale = new Vector3(
                ghost.BaseScale.x * scaleFactor,
                ghost.BaseScale.y * scaleFactor,
                1f);

            // Flash bright white initially, then fade alpha out cleanly
            Color flashColor = Color.Lerp(Color.white, ghost.BaseColor, Mathf.Clamp01(t * 2.2f));
            flashColor.a = 1f - t * t;
            ghost.Renderer.color = flashColor;

            if (t >= 1f)
            {
                ghost.Renderer.gameObject.SetActive(false);
                ghostPool.Push(ghost.Renderer);
                activeGhosts.RemoveAt(i);
            }
            else
            {
                activeGhosts[i] = ghost;
            }
        }
    }

    private void OnBrickDestroyed(ImpactInfo info)
    {
        EnsureResources();
        SpawnParticleBurst(info);

        if (enableBrickGhostPop)
        {
            SpawnBrickGhost(info);
        }
    }

    private void SpawnParticleBurst(ImpactInfo info)
    {
        ParticleSystem ps = GetAvailableParticleSystem();
        ps.transform.position = new Vector3(info.Center.x, info.Center.y, -0.1f);
        ps.gameObject.SetActive(true);

        Color baseColor = info.Color;
        baseColor.a = 1f;
        Color brightColor = Color.Lerp(baseColor, Color.white, 0.45f);

        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(particleLifetime * 0.75f, particleLifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(particleSize * 0.65f, particleSize * 1.25f);
        main.startColor = new ParticleSystem.MinMaxGradient(baseColor, brightColor);
        main.gravityModifier = gravityModifier;

        var shape = ps.shape;
        shape.scale = new Vector3(info.Size.x * 0.8f, info.Size.y * 0.8f, 0.1f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        Vector2 bounceDir = info.Normal.sqrMagnitude > 0.001f ? -info.Normal.normalized : Vector2.up;
        vel.x = new ParticleSystem.MinMaxCurve(bounceDir.x * 1.4f - 0.8f, bounceDir.x * 1.4f + 0.8f);
        vel.y = new ParticleSystem.MinMaxCurve(bounceDir.y * 1.4f - 0.4f, bounceDir.y * 1.4f + 1.2f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        ps.Clear();
        ps.Emit(particlesPerBurst);
    }

    private void SpawnBrickGhost(ImpactInfo info)
    {
        SpriteRenderer sr = ghostPool.Count > 0 ? ghostPool.Pop() : CreateGhostInstance();
        sr.transform.position = new Vector3(info.Center.x, info.Center.y, -0.05f);
        sr.transform.localScale = new Vector3(info.Size.x, info.Size.y, 1f);

        Color c = info.Color;
        c.a = 1f;
        sr.color = Color.white;
        sr.gameObject.SetActive(true);

        activeGhosts.Add(new ActiveGhost
        {
            Renderer = sr,
            BaseScale = new Vector3(info.Size.x, info.Size.y, 1f),
            BaseColor = c,
            Elapsed = 0f,
            Duration = ghostDuration
        });
    }

    private void EnsureResources()
    {
        if (poolRoot == null)
        {
            GameObject rootObj = new GameObject("BrickImpactPool");
            rootObj.transform.SetParent(transform, false);
            poolRoot = rootObj.transform;
        }

        if (sharedSquareSprite == null)
        {
            // Create a crisp 32x32 soft-rounded square sprite for particles and ghost pop
            const int res = 32;
            Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float nx = Mathf.Abs((x + 0.5f) / res * 2f - 1f);
                    float ny = Mathf.Abs((y + 0.5f) / res * 2f - 1f);
                    float edge = Mathf.Max(nx, ny);
                    float alpha = Mathf.Clamp01((1f - edge) * 8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();

            sharedSquareSprite = Sprite.Create(
                tex,
                new Rect(0, 0, res, res),
                new Vector2(0.5f, 0.5f),
                res);
        }

        if (sharedParticleMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            sharedParticleMaterial = new Material(shader);
            sharedParticleMaterial.mainTexture = sharedSquareSprite.texture;
        }
    }

    private void PrewarmPools()
    {
        for (int i = particlePool.Count; i < initialPoolSize; i++)
        {
            ParticleSystem ps = CreateParticleSystemInstance();
            ps.gameObject.SetActive(false);
            particlePool.Add(ps);
        }

        for (int i = ghostPool.Count; i < initialPoolSize; i++)
        {
            SpriteRenderer sr = CreateGhostInstance();
            sr.gameObject.SetActive(false);
            ghostPool.Push(sr);
        }
    }

    private ParticleSystem GetAvailableParticleSystem()
    {
        for (int i = 0; i < particlePool.Count; i++)
        {
            ParticleSystem candidate = particlePool[i];
            if (candidate != null && !candidate.IsAlive(true))
            {
                return candidate;
            }
        }

        ParticleSystem created = CreateParticleSystemInstance();
        particlePool.Add(created);
        return created;
    }

    private ParticleSystem CreateParticleSystemInstance()
    {
        GameObject go = new GameObject($"BrickParticleBurst_{particlePool.Count}");
        go.transform.SetParent(poolRoot, false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = particleLifetime;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 64;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.85f),
            new Keyframe(0.2f, 1.1f),
            new Keyframe(1f, 0f));
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.55f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(grad);

        var rotOverLifetime = ps.rotationOverLifetime;
        rotOverLifetime.enabled = true;
        rotOverLifetime.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = sharedParticleMaterial;
        renderer.sortingOrder = 10;

        return ps;
    }

    private SpriteRenderer CreateGhostInstance()
    {
        GameObject go = new GameObject("BrickGhostPop");
        go.transform.SetParent(poolRoot, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sharedSquareSprite;
        sr.sortingOrder = 8;
        return sr;
    }
}
