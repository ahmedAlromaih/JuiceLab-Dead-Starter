using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Improvement 5: Additional Technique (Ball Motion Trail + Restrained Camera Shake + Life-Loss Visual Cue).
/// 1) Adds a tapered TrailRenderer on Ball/Visual to clarify trajectory and speed, clearing cleanly on respawn.
/// 2) Adds restrained directional camera shake on brick destruction and ball loss, with an explicit
///    Inspector boolean toggle (enableCameraShake) to disable camera shake at any time.
/// 3) Adds a brief red screen flash on BallLost so life loss is unmistakably visible even when audio is muted.
/// </summary>
public class BallTrailAndCameraFeedback : MonoBehaviour
{
    [Header("References (Auto-resolved if left empty)")]
    [SerializeField] private Transform ballVisual;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private Canvas hudCanvas;

    [Header("Ball Motion Trail")]
    [Tooltip("Enables a smooth tapered motion trail behind the ball to improve trajectory readability.")]
    [SerializeField] private bool enableBallTrail = true;

    [Tooltip("Trail duration in seconds. Tuned to 0.16s so the ball stays crisp without long screen clutter.")]
    [Range(0.05f, 0.5f)]
    [SerializeField] private float trailTime = 0.16f;

    [Tooltip("Starting width of the ball trail in world units.")]
    [Range(0.1f, 0.6f)]
    [SerializeField] private float trailStartWidth = 0.34f;

    [SerializeField] private Color trailStartColor = new Color(0.55f, 0.92f, 1f, 0.65f);
    [SerializeField] private Color trailEndColor = new Color(0.25f, 0.65f, 1f, 0f);

    [Header("Camera Shake (Inspector Toggleable)")]
    [Tooltip("Inspector setting that enables or disables all camera shake. Uncheck to disable camera shake completely.")]
    [SerializeField] private bool enableCameraShake = true;

    [Tooltip("Shake amplitude on brick destruction. Tuned down from 0.15 to 0.065 after playtesting for better readability.")]
    [Range(0f, 0.3f)]
    [SerializeField] private float brickShakeIntensity = 0.065f;

    [Tooltip("Duration of the subtle camera nudge when a brick breaks.")]
    [Range(0.02f, 0.25f)]
    [SerializeField] private float brickShakeDuration = 0.085f;

    [Tooltip("Shake amplitude when the ball is lost in the DeathZone.")]
    [Range(0f, 0.5f)]
    [SerializeField] private float ballLostShakeIntensity = 0.18f;

    [Tooltip("Duration of camera shake when the ball is lost.")]
    [Range(0.05f, 0.5f)]
    [SerializeField] private float ballLostShakeDuration = 0.24f;

    [Header("Life-Loss Visual Cue (For Muted-Audio Readability)")]
    [Tooltip("Flashes a soft red screen overlay when a ball is lost so the event is clear even with audio muted.")]
    [SerializeField] private bool enableLifeLossFlash = true;

    [Range(0.05f, 0.5f)]
    [SerializeField] private float lifeLossFlashAlpha = 0.24f;

    [Range(0.1f, 0.6f)]
    [SerializeField] private float lifeLossFlashDuration = 0.32f;

    [SerializeField] private Color lifeLossFlashColor = new Color(1f, 0.18f, 0.28f, 1f);

    private TrailRenderer trailRenderer;
    private Material trailMaterial;
    private Image screenFlashImage;

    private Vector3 cameraBaseLocalPos;
    private bool cameraBaseCached;

    private float shakeTimer = -1f;
    private float currentShakeDuration;
    private float currentShakeIntensity;
    private Vector2 currentShakeBias;

    private float flashTimer = -1f;

    private void Awake()
    {
        ResolveReferences();
        SetupBallTrail();
        SetupScreenFlashOverlay();
    }

    private void OnEnable()
    {
        ResolveReferences();
        SetupBallTrail();
        SetupScreenFlashOverlay();

        if (trailRenderer != null)
        {
            trailRenderer.emitting = enableBallTrail;
            trailRenderer.Clear();
        }

        GameEvents.BrickDestroyed += OnBrickDestroyed;
        GameEvents.BallLost += OnBallLost;
    }

    private void OnDisable()
    {
        GameEvents.BrickDestroyed -= OnBrickDestroyed;
        GameEvents.BallLost -= OnBallLost;

        ResetCameraPosition();

        if (trailRenderer != null)
        {
            trailRenderer.Clear();
            trailRenderer.emitting = false;
        }

        if (screenFlashImage != null)
        {
            Color c = lifeLossFlashColor;
            c.a = 0f;
            screenFlashImage.color = c;
        }
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        UpdateCameraShake(dt);
        UpdateScreenFlash(dt);

        if (trailRenderer != null && trailRenderer.emitting != enableBallTrail)
        {
            trailRenderer.emitting = enableBallTrail;
        }
    }

    private void OnBrickDestroyed(ImpactInfo info)
    {
        if (enableCameraShake)
        {
            Vector2 bias = info.Normal.sqrMagnitude > 0.001f ? -info.Normal.normalized : Random.insideUnitCircle.normalized;
            TriggerShake(brickShakeIntensity, brickShakeDuration, bias);
        }

        if (trailRenderer != null && enableBallTrail)
        {
            Color tint = Color.Lerp(trailStartColor, info.Color, 0.45f);
            tint.a = trailStartColor.a;
            ApplyTrailGradient(tint, trailEndColor);
        }
    }

    private void OnBallLost()
    {
        if (enableCameraShake)
        {
            TriggerShake(ballLostShakeIntensity, ballLostShakeDuration, Vector2.down);
        }

        if (enableLifeLossFlash)
        {
            flashTimer = 0f;
        }

        if (trailRenderer != null && isActiveAndEnabled)
        {
            StartCoroutine(ClearTrailAfterRespawnRoutine());
        }
    }

    private IEnumerator ClearTrailAfterRespawnRoutine()
    {
        // Clear immediately and on the next frame so teleporting the ball to startPosition leaves no streak
        trailRenderer.emitting = false;
        trailRenderer.Clear();
        yield return null;
        if (trailRenderer != null)
        {
            trailRenderer.Clear();
            ApplyTrailGradient(trailStartColor, trailEndColor);
            trailRenderer.emitting = enableBallTrail;
        }
    }

    private void TriggerShake(float intensity, float duration, Vector2 directionalBias)
    {
        if (!enableCameraShake || targetCamera == null) return;

        // If a stronger shake is already active (e.g. BallLost), don't overwrite it with a weaker brick shake
        if (shakeTimer >= 0f && currentShakeIntensity > intensity) return;

        currentShakeIntensity = intensity;
        currentShakeDuration = Mathf.Max(0.01f, duration);
        currentShakeBias = directionalBias;
        shakeTimer = 0f;
    }

    private void UpdateCameraShake(float dt)
    {
        if (!enableCameraShake)
        {
            if (shakeTimer >= 0f)
            {
                shakeTimer = -1f;
                ResetCameraPosition();
            }
            return;
        }

        if (shakeTimer < 0f || targetCamera == null) return;

        shakeTimer += dt;
        float t = shakeTimer / currentShakeDuration;
        if (t >= 1f)
        {
            shakeTimer = -1f;
            ResetCameraPosition();
            return;
        }

        float damper = (1f - t) * (1f - t);
        Vector2 randomJitter = Random.insideUnitCircle * 0.65f;
        Vector2 combinedOffset = (currentShakeBias * 0.35f + randomJitter) * (currentShakeIntensity * damper);

        targetCamera.transform.localPosition = cameraBaseLocalPos + new Vector3(combinedOffset.x, combinedOffset.y, 0f);
    }

    private void UpdateScreenFlash(float dt)
    {
        if (flashTimer < 0f || screenFlashImage == null) return;

        flashTimer += dt;
        float t = Mathf.Clamp01(flashTimer / Mathf.Max(0.01f, lifeLossFlashDuration));

        Color c = lifeLossFlashColor;
        c.a = lifeLossFlashAlpha * (1f - t) * (1f - t);
        screenFlashImage.color = c;

        if (t >= 1f)
        {
            flashTimer = -1f;
            c.a = 0f;
            screenFlashImage.color = c;
        }
    }

    private void ResolveReferences()
    {
        if (targetCamera == null) targetCamera = Camera.main;
        if (targetCamera != null && !cameraBaseCached)
        {
            cameraBaseLocalPos = targetCamera.transform.localPosition;
            cameraBaseCached = true;
        }

        if (ballVisual == null)
        {
            Ball ball = FindFirstObjectByType<Ball>();
            if (ball != null)
            {
                Transform child = ball.transform.Find("Visual");
                ballVisual = child != null ? child : ball.transform;
            }
        }

        if (hudCanvas == null)
        {
            hudCanvas = FindFirstObjectByType<Canvas>();
        }
    }

    private void SetupBallTrail()
    {
        if (ballVisual == null) return;

        trailRenderer = ballVisual.GetComponent<TrailRenderer>();
        if (trailRenderer == null)
        {
            trailRenderer = ballVisual.gameObject.AddComponent<TrailRenderer>();
        }

        if (trailMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            trailMaterial = new Material(shader);
        }

        trailRenderer.sharedMaterial = trailMaterial;
        trailRenderer.time = trailTime;
        trailRenderer.minVertexDistance = 0.05f;
        trailRenderer.numCornerVertices = 4;
        trailRenderer.numCapVertices = 4;
        trailRenderer.sortingOrder = -1;

        AnimationCurve widthCurve = new AnimationCurve(
            new Keyframe(0f, trailStartWidth),
            new Keyframe(1f, 0f));
        trailRenderer.widthCurve = widthCurve;

        ApplyTrailGradient(trailStartColor, trailEndColor);
        trailRenderer.emitting = enableBallTrail;
    }

    private void ApplyTrailGradient(Color startColor, Color endColor)
    {
        if (trailRenderer == null) return;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(startColor, 0f), new GradientColorKey(endColor, 1f) },
            new[] { new GradientAlphaKey(startColor.a, 0f), new GradientAlphaKey(0f, 1f) });
        trailRenderer.colorGradient = gradient;
    }

    private void SetupScreenFlashOverlay()
    {
        if (hudCanvas == null || screenFlashImage != null) return;

        Transform existing = hudCanvas.transform.Find("LifeLossFlashOverlay");
        if (existing != null)
        {
            screenFlashImage = existing.GetComponent<Image>();
        }
        else
        {
            GameObject overlayObj = new GameObject("LifeLossFlashOverlay");
            overlayObj.transform.SetParent(hudCanvas.transform, false);
            RectTransform rt = overlayObj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            screenFlashImage = overlayObj.AddComponent<Image>();
            screenFlashImage.raycastTarget = false;
        }

        if (screenFlashImage != null)
        {
            Color c = lifeLossFlashColor;
            c.a = 0f;
            screenFlashImage.color = c;
        }
    }

    private void ResetCameraPosition()
    {
        if (targetCamera != null && cameraBaseCached)
        {
            targetCamera.transform.localPosition = cameraBaseLocalPos;
        }
    }
}
