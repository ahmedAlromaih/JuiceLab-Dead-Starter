using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Improvement 3: Event-Based Audio.
/// Plays distinguishable, balanced sounds for paddle contact, brick destruction, wall bounce, and ball loss.
/// Uses a round-robin AudioSource pool, combo-scaled pitch progression, and rapid-hit volume ducking
/// so repeated events remain clean and balanced without clipping.
/// </summary>
public class GameFeelAudioFeedback : MonoBehaviour
{
    [Header("Event Audio Clips (Assets/_Project/Audio)")]
    [Tooltip("Bouncy pop played when the ball hits the paddle.")]
    [SerializeField] private AudioClip paddleHitClip;

    [Tooltip("Crisp chime/pop played when a brick is destroyed.")]
    [SerializeField] private AudioClip brickDestroyedClip;

    [Tooltip("Subtle low tap played when the ball bounces off a wall.")]
    [SerializeField] private AudioClip wallHitClip;

    [Tooltip("Distinct descending tone played when the ball enters the DeathZone.")]
    [SerializeField] private AudioClip ballLostClip;

    [Header("Volume & Balance")]
    [Range(0f, 1f)]
    [SerializeField] private float masterVolume = 0.85f;

    [Range(0f, 1f)]
    [SerializeField] private float paddleVolume = 0.78f;

    [Range(0f, 1f)]
    [SerializeField] private float brickVolume = 0.72f;

    [Range(0f, 1f)]
    [SerializeField] private float wallVolume = 0.28f;

    [Range(0f, 1f)]
    [SerializeField] private float ballLostVolume = 0.88f;

    [Header("Combo Pitch & Rapid-Hit Protection")]
    [Tooltip("Pitch increase per consecutive brick broken before touching the paddle.")]
    [Range(0f, 0.15f)]
    [SerializeField] private float comboPitchStep = 0.06f;

    [Tooltip("Maximum pitch cap during long brick combos so high combos stay pleasant.")]
    [Range(1f, 2f)]
    [SerializeField] private float maxComboPitch = 1.55f;

    [Tooltip("Minimum interval in seconds between brick destruction sounds to prevent clipping on simultaneous hits.")]
    [Range(0.01f, 0.1f)]
    [SerializeField] private float minBrickSoundInterval = 0.025f;

    [SerializeField] private int audioSourcePoolSize = 6;

    private readonly List<AudioSource> sourcePool = new List<AudioSource>();
    private int poolIndex;
    private float lastBrickSoundTime = -10f;

    private void Awake()
    {
        EnsureAudioPool();
        EnsureClipsFallback();
    }

    private void OnEnable()
    {
        GameEvents.BallHitPaddle += OnBallHitPaddle;
        GameEvents.BrickDestroyed += OnBrickDestroyed;
        GameEvents.BallHitWall += OnBallHitWall;
        GameEvents.BallLost += OnBallLost;
    }

    private void OnDisable()
    {
        GameEvents.BallHitPaddle -= OnBallHitPaddle;
        GameEvents.BrickDestroyed -= OnBrickDestroyed;
        GameEvents.BallHitWall -= OnBallHitWall;
        GameEvents.BallLost -= OnBallLost;
    }

    private void OnBallHitPaddle(ImpactInfo info)
    {
        float pitch = Random.Range(0.96f, 1.05f);
        PlayClip(paddleHitClip, paddleVolume * masterVolume, pitch);
    }

    private void OnBrickDestroyed(ImpactInfo info)
    {
        float now = Time.unscaledTime;
        float dt = now - lastBrickSoundTime;
        if (dt < minBrickSoundInterval) return;

        // Subtle gain ducking when multiple bricks break rapidly within 80ms
        float rapidDuck = dt < 0.08f ? 0.78f : 1.0f;
        lastBrickSoundTime = now;

        int combo = Mathf.Max(1, info.Combo);
        float pitch = Mathf.Min(1.0f + (combo - 1) * comboPitchStep, maxComboPitch);
        PlayClip(brickDestroyedClip, brickVolume * rapidDuck * masterVolume, pitch);
    }

    private void OnBallHitWall(ImpactInfo info)
    {
        float pitch = Random.Range(0.94f, 1.04f);
        PlayClip(wallHitClip, wallVolume * masterVolume, pitch);
    }

    private void OnBallLost()
    {
        PlayClip(ballLostClip, ballLostVolume * masterVolume, 1.0f);
    }

    private void PlayClip(AudioClip clip, float volume, float pitch)
    {
        if (clip == null || volume <= 0.001f) return;
        EnsureAudioPool();

        AudioSource src = sourcePool[poolIndex];
        poolIndex = (poolIndex + 1) % sourcePool.Count;

        src.pitch = pitch;
        src.volume = Mathf.Clamp01(volume);
        src.clip = clip;
        src.Play();
    }

    private void EnsureAudioPool()
    {
        if (sourcePool.Count > 0) return;

        int count = Mathf.Max(2, audioSourcePoolSize);
        for (int i = 0; i < count; i++)
        {
            GameObject child = new GameObject($"AudioVoice_{i}");
            child.transform.SetParent(transform, false);
            AudioSource src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f; // 2D arcade audio
            sourcePool.Add(src);
        }
    }

    private void EnsureClipsFallback()
    {
        // Runtime procedural fallback if any AudioClip reference is ever unassigned
        if (paddleHitClip == null) paddleHitClip = CreateFallbackClip("PaddleHit_Fallback", 0.11f, 260f, 440f);
        if (brickDestroyedClip == null) brickDestroyedClip = CreateFallbackClip("BrickBreak_Fallback", 0.15f, 587f, 880f);
        if (wallHitClip == null) wallHitClip = CreateFallbackClip("WallHit_Fallback", 0.06f, 200f, 120f);
        if (ballLostClip == null) ballLostClip = CreateFallbackClip("BallLost_Fallback", 0.42f, 400f, 145f);
    }

    private static AudioClip CreateFallbackClip(string clipName, float duration, float startFreq, float endFreq)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(duration * sampleRate));
        float[] data = new float[sampleCount];
        float phase = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            phase += 2f * Mathf.PI * freq / sampleRate;
            float env = Mathf.Sin(Mathf.Min(1f, t * 20f) * Mathf.PI * 0.5f) * (1f - t);
            data[i] = Mathf.Sin(phase) * env * 0.7f;
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
