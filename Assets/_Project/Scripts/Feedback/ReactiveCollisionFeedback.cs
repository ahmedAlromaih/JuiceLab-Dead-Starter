using UnityEngine;

/// <summary>
/// Improvement 2: Reactive Animation (Squash & Stretch + Visual Recoil + Impact Flash).
/// Animates ONLY the visual child objects (Paddle/Visual and Ball/Visual) on collision,
/// leaving the parent Rigidbody2D and Collider2D completely untouched.
/// Computes all transforms relative to cached baseline values so repeated rapid collisions
/// never cause permanent stretching, drift, or displacement.
/// </summary>
public class ReactiveCollisionFeedback : MonoBehaviour
{
    [Header("Visual Child References (Auto-resolved if left empty)")]
    [Tooltip("Visual child of the Paddle (must NOT have the BoxCollider2D).")]
    [SerializeField] private Transform paddleVisual;

    [Tooltip("Visual child of the Ball (must NOT have the CircleCollider2D).")]
    [SerializeField] private Transform ballVisual;

    [Header("Paddle Squash, Stretch & Recoil")]
    [Tooltip("Horizontal stretch and vertical squash applied to Paddle/Visual on ball contact.")]
    [SerializeField] private Vector2 paddleSquashScale = new Vector2(1.26f, 0.68f);

    [Tooltip("Downward visual recoil offset in local space when the ball hits the paddle.")]
    [Range(0f, 0.4f)]
    [SerializeField] private float paddleRecoilDistance = 0.14f;

    [Tooltip("Maximum visual tilt angle (degrees) when the ball strikes near the paddle edges.")]
    [Range(0f, 15f)]
    [SerializeField] private float paddleEdgeTiltAngle = 5.5f;

    [Tooltip("Duration of the elastic paddle rebound animation in seconds.")]
    [Range(0.05f, 0.5f)]
    [SerializeField] private float paddleAnimDuration = 0.20f;

    [Tooltip("Highlight color flashed on Paddle/Visual upon ball contact.")]
    [SerializeField] private Color paddleFlashColor = new Color(1f, 0.94f, 0.55f, 1f);

    [Header("Ball Squash & Stretch")]
    [Tooltip("Stretch/squash scale applied to Ball/Visual on any collision (paddle, brick, or wall).")]
    [SerializeField] private Vector2 ballImpactScale = new Vector2(1.30f, 0.72f);

    [Tooltip("Duration of the ball's elastic return to a circle in seconds.")]
    [Range(0.05f, 0.4f)]
    [SerializeField] private float ballAnimDuration = 0.15f;

    [Tooltip("Highlight tint flashed on Ball/Visual upon brick or paddle impact.")]
    [SerializeField] private Color ballFlashColor = new Color(1f, 0.95f, 0.55f, 1f);

    private SpriteRenderer[] paddleRenderers;
    private SpriteRenderer[] ballRenderers;
    private Transform paddleRoot;

    private Vector3 paddleBaseScale = Vector3.one;
    private Vector3 paddleBaseLocalPos = Vector3.zero;
    private Quaternion paddleBaseLocalRot = Quaternion.identity;
    private Color paddleBaseColor = Color.white;

    private Vector3 ballBaseScale = Vector3.one;
    private Vector3 ballBaseLocalPos = Vector3.zero;
    private Quaternion ballBaseLocalRot = Quaternion.identity;
    private Color ballBaseColor = Color.white;

    private float paddleTimer = -1f;
    private float currentPaddleTilt;

    private float ballTimer = -1f;
    private Color currentBallTargetFlash = Color.white;

    private void Awake()
    {
        ResolveTargetsAndCacheBaselines();
    }

    private void OnEnable()
    {
        ResolveTargetsAndCacheBaselines();
        GameEvents.BallHitPaddle += OnBallHitPaddle;
        GameEvents.BallHitWall += OnBallHitWall;
        GameEvents.BrickDestroyed += OnBrickDestroyed;
    }

    private void OnDisable()
    {
        GameEvents.BallHitPaddle -= OnBallHitPaddle;
        GameEvents.BallHitWall -= OnBallHitWall;
        GameEvents.BrickDestroyed -= OnBrickDestroyed;

        RestoreAllBaselines();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        UpdatePaddleAnimation(dt);
        UpdateBallAnimation(dt);
    }

    private void OnBallHitPaddle(ImpactInfo info)
    {
        RefreshRenderersIfNeeded();
        paddleTimer = 0f;
        if (paddleRoot != null)
        {
            float offset = Mathf.Clamp(info.Point.x - paddleRoot.position.x, -1.5f, 1.5f) / 1.5f;
            currentPaddleTilt = -offset * paddleEdgeTiltAngle;
        }
        else
        {
            currentPaddleTilt = 0f;
        }

        TriggerBallImpact(paddleFlashColor);
    }

    private void OnBallHitWall(ImpactInfo info)
    {
        RefreshRenderersIfNeeded();
        TriggerBallImpact(Color.Lerp(ballBaseColor, paddleFlashColor, 0.5f));
    }

    private void OnBrickDestroyed(ImpactInfo info)
    {
        RefreshRenderersIfNeeded();
        Color flash = Color.Lerp(info.Color, ballFlashColor, 0.5f);
        flash.a = 1f;
        TriggerBallImpact(flash);
    }

    private void TriggerBallImpact(Color flashTint)
    {
        ballTimer = 0f;
        currentBallTargetFlash = flashTint;
    }

    private void UpdatePaddleAnimation(float dt)
    {
        if (paddleTimer < 0f || paddleVisual == null) return;

        paddleTimer += dt;
        float t = paddleTimer / Mathf.Max(0.01f, paddleAnimDuration);

        if (t >= 1f)
        {
            paddleTimer = -1f;
            ResetPaddleBaseline();
            return;
        }

        // Damped spring envelope: starts at 1, crosses 0 for a subtle elastic rebound, decays to 0
        float envelope = Mathf.Exp(-4.5f * t) * Mathf.Cos(t * Mathf.PI * 1.65f);

        float scaleX = Mathf.LerpUnclamped(1f, paddleSquashScale.x, envelope);
        float scaleY = Mathf.LerpUnclamped(1f, paddleSquashScale.y, envelope);
        paddleVisual.localScale = new Vector3(
            paddleBaseScale.x * scaleX,
            paddleBaseScale.y * scaleY,
            paddleBaseScale.z);

        float recoilEnvelope = Mathf.Sin(t * Mathf.PI) * (1f - t);
        paddleVisual.localPosition = paddleBaseLocalPos + new Vector3(0f, -paddleRecoilDistance * recoilEnvelope, 0f);
        paddleVisual.localRotation = Quaternion.Euler(0f, 0f, currentPaddleTilt * recoilEnvelope);

        float colorT = Mathf.Clamp01(1f - t * 1.8f);
        SetRenderersColor(paddleRenderers, Color.Lerp(paddleBaseColor, paddleFlashColor, colorT));
    }

    private void UpdateBallAnimation(float dt)
    {
        if (ballTimer < 0f || ballVisual == null) return;

        ballTimer += dt;
        float t = ballTimer / Mathf.Max(0.01f, ballAnimDuration);

        if (t >= 1f)
        {
            ballTimer = -1f;
            ResetBallBaseline();
            return;
        }

        float envelope = Mathf.Exp(-5.0f * t) * Mathf.Cos(t * Mathf.PI * 1.5f);
        float scaleX = Mathf.LerpUnclamped(1f, ballImpactScale.x, envelope);
        float scaleY = Mathf.LerpUnclamped(1f, ballImpactScale.y, envelope);

        ballVisual.localScale = new Vector3(
            ballBaseScale.x * scaleX,
            ballBaseScale.y * scaleY,
            ballBaseScale.z);

        float colorT = Mathf.Clamp01(1f - t * 1.6f);
        SetRenderersColor(ballRenderers, Color.Lerp(ballBaseColor, currentBallTargetFlash, colorT));
    }

    private void ResolveTargetsAndCacheBaselines()
    {
        if (paddleVisual == null)
        {
            Paddle paddle = FindFirstObjectByType<Paddle>();
            if (paddle != null)
            {
                paddleRoot = paddle.transform;
                Transform child = paddle.transform.Find("Visual");
                if (child != null) paddleVisual = child;
            }
        }
        else if (paddleRoot == null)
        {
            paddleRoot = paddleVisual.parent;
        }

        if (ballVisual == null)
        {
            Ball ball = FindFirstObjectByType<Ball>();
            if (ball != null)
            {
                Transform child = ball.transform.Find("Visual");
                if (child != null) ballVisual = child;
            }
        }

        if (paddleVisual != null)
        {
            paddleBaseScale = Vector3.one;
            paddleBaseLocalPos = Vector3.zero;
            paddleBaseLocalRot = Quaternion.identity;
            paddleRenderers = paddleVisual.GetComponentsInChildren<SpriteRenderer>(true);
        }

        if (ballVisual != null)
        {
            ballBaseScale = Vector3.one;
            ballBaseLocalPos = Vector3.zero;
            ballBaseLocalRot = Quaternion.identity;
            ballRenderers = ballVisual.GetComponentsInChildren<SpriteRenderer>(true);
        }
    }

    private void RefreshRenderersIfNeeded()
    {
        if (paddleVisual != null && (paddleRenderers == null || paddleRenderers.Length <= 1))
        {
            paddleRenderers = paddleVisual.GetComponentsInChildren<SpriteRenderer>(true);
        }
        if (ballVisual != null && (ballRenderers == null || ballRenderers.Length <= 1))
        {
            ballRenderers = ballVisual.GetComponentsInChildren<SpriteRenderer>(true);
        }
    }

    private static void SetRenderersColor(SpriteRenderer[] renderers, Color color)
    {
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].enabled)
            {
                renderers[i].color = color;
            }
        }
    }

    private void ResetPaddleBaseline()
    {
        if (paddleVisual == null) return;
        paddleVisual.localScale = paddleBaseScale;
        paddleVisual.localPosition = paddleBaseLocalPos;
        paddleVisual.localRotation = paddleBaseLocalRot;
        SetRenderersColor(paddleRenderers, paddleBaseColor);
    }

    private void ResetBallBaseline()
    {
        if (ballVisual == null) return;
        ballVisual.localScale = ballBaseScale;
        ballVisual.localPosition = ballBaseLocalPos;
        ballVisual.localRotation = ballBaseLocalRot;
        SetRenderersColor(ballRenderers, ballBaseColor);
    }

    private void RestoreAllBaselines()
    {
        paddleTimer = -1f;
        ballTimer = -1f;
        ResetPaddleBaseline();
        ResetBallBaseline();
    }
}
