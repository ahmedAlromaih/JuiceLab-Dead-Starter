using TMPro;
using UnityEngine;

/// <summary>
/// Improvement 4: Interface Feedback (Animated Score & Lives HUD + "GOAL! / SIUUU!" Popup).
/// Takes ownership of HUD score text via HUD.ScoreHandledExternally while enabled,
/// animates score additions with a scale punch, golden color flash, smooth counter roll,
/// and a celebratory "GOAL! +10" / "SIUUU!" banner popup, and restores normal HUD ownership in OnDisable.
/// </summary>
public class ScoreHudFeedback : MonoBehaviour
{
    [Header("HUD References (Auto-resolved if left empty)")]
    [SerializeField] private HUD hud;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text livesText;

    [Header("Score Punch & Counter Animation")]
    [Tooltip("Base scale multiplier applied to ScoreText when points are added.")]
    [Range(1.05f, 1.6f)]
    [SerializeField] private float scorePunchScale = 1.26f;

    [Tooltip("Extra scale boost per combo step, capped so UI never clips off-screen.")]
    [Range(0f, 0.08f)]
    [SerializeField] private float comboScaleBonus = 0.025f;

    [Tooltip("Maximum allowed scale multiplier during high combos.")]
    [Range(1.1f, 1.75f)]
    [SerializeField] private float maxScoreScale = 1.42f;

    [Tooltip("Duration of the score scale punch and color highlight in seconds.")]
    [Range(0.08f, 0.5f)]
    [SerializeField] private float scoreAnimDuration = 0.22f;

    [Tooltip("Highlight color flashed on ScoreText when points are added.")]
    [SerializeField] private Color scoreGainColor = new Color(1f, 0.88f, 0.35f, 1f);

    [Header("Goal / SIUUU! Callout Popup")]
    [Tooltip("Shows a brief animated GOAL! / SIUUU! callout under the score when a goal target is destroyed.")]
    [SerializeField] private bool enableGoalCallout = true;

    [SerializeField] private float goalCalloutDuration = 0.55f;

    [Header("Lives Loss Feedback")]
    [Tooltip("Scale multiplier applied to LivesText when a life is lost.")]
    [SerializeField] private float livesPulseScale = 1.28f;

    [Tooltip("Warning color flashed on LivesText when a life is lost.")]
    [SerializeField] private Color livesLostColor = new Color(1f, 0.32f, 0.42f, 1f);

    [SerializeField] private float livesAnimDuration = 0.32f;

    private Vector3 scoreBaseScale = Vector3.one;
    private Color scoreBaseColor = Color.white;

    private Vector3 livesBaseScale = Vector3.one;
    private Vector2 livesBaseAnchoredPos;
    private Color livesBaseColor = Color.white;
    private bool baselinesCached;

    private TMP_Text goalCalloutText;
    private Vector2 calloutBaseAnchoredPos;
    private float calloutTimer = -1f;

    private int displayedScore;
    private int targetScore;
    private float startRollScore;
    private int lastCombo = 1;

    private float scoreTimer = -1f;
    private float livesTimer = -1f;

    private void Awake()
    {
        ResolveReferencesAndCacheBaselines();
        EnsureGoalCalloutText();
    }

    private void OnEnable()
    {
        ResolveReferencesAndCacheBaselines();
        EnsureGoalCalloutText();

        if (hud != null)
        {
            hud.ScoreHandledExternally = true;
        }

        if (GameManager.Instance != null)
        {
            displayedScore = GameManager.Instance.Score;
            targetScore = displayedScore;
        }

        UpdateScoreTextString(displayedScore);

        GameEvents.ScoreChanged += OnScoreChanged;
        GameEvents.BrickDestroyed += OnBrickDestroyed;
        GameEvents.LivesChanged += OnLivesChanged;
    }

    private void OnDisable()
    {
        GameEvents.ScoreChanged -= OnScoreChanged;
        GameEvents.BrickDestroyed -= OnBrickDestroyed;
        GameEvents.LivesChanged -= OnLivesChanged;

        ResetScoreVisuals();
        ResetLivesVisuals();
        HideGoalCallout();

        if (hud != null)
        {
            hud.ScoreHandledExternally = false;
            hud.RefreshScore();
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        UpdateScoreAnimation(dt);
        UpdateLivesAnimation(dt);
        UpdateGoalCallout(dt);
    }

    private void OnBrickDestroyed(ImpactInfo info)
    {
        lastCombo = Mathf.Max(1, info.Combo);

        if (enableGoalCallout && goalCalloutText != null)
        {
            calloutTimer = 0f;
            goalCalloutText.text = lastCombo >= 3
                ? $"SIUUU! GOAL x{lastCombo} (+10)"
                : (lastCombo == 2 ? "BRACE! GOAL x2 (+10)" : "GOAL! +10");
            Color c = lastCombo >= 3 ? new Color(1f, 0.88f, 0.25f, 1f) : new Color(0.45f, 1f, 0.65f, 1f);
            goalCalloutText.color = c;
            goalCalloutText.gameObject.SetActive(true);
        }
    }

    private void OnScoreChanged(int newScore)
    {
        // When all lives are lost and score resets to 0, snap immediately without celebratory punch
        if (newScore <= 0)
        {
            targetScore = 0;
            displayedScore = 0;
            startRollScore = 0f;
            scoreTimer = -1f;
            lastCombo = 1;
            UpdateScoreTextString(0);
            ResetScoreVisuals();
            HideGoalCallout();
            return;
        }

        startRollScore = displayedScore;
        targetScore = newScore;
        scoreTimer = 0f;
    }

    private void OnLivesChanged(int newLives)
    {
        livesTimer = 0f;
    }

    private void UpdateScoreAnimation(float dt)
    {
        if (scoreTimer < 0f || scoreText == null) return;

        scoreTimer += dt;
        float t = Mathf.Clamp01(scoreTimer / Mathf.Max(0.01f, scoreAnimDuration));

        // Smoothly roll displayed integer score and guarantee exact targetScore on completion
        float rollT = Mathf.Clamp01(t * 1.45f);
        displayedScore = t >= 1f
            ? targetScore
            : Mathf.RoundToInt(Mathf.Lerp(startRollScore, targetScore, 1f - (1f - rollT) * (1f - rollT)));
        UpdateScoreTextString(displayedScore);

        // Elastic scale punch: pops quickly in first 25%, eases smoothly back to 1.0
        float peakScale = Mathf.Min(scorePunchScale + (lastCombo - 1) * comboScaleBonus, maxScoreScale);
        float scaleFactor;
        if (t < 0.25f)
        {
            float upT = t / 0.25f;
            scaleFactor = Mathf.Lerp(1f, peakScale, 1f - (1f - upT) * (1f - upT));
        }
        else
        {
            float downT = (t - 0.25f) / 0.75f;
            scaleFactor = Mathf.Lerp(peakScale, 1f, downT * (2f - downT));
        }

        scoreText.rectTransform.localScale = scoreBaseScale * scaleFactor;
        scoreText.color = Color.Lerp(scoreGainColor, scoreBaseColor, t * t);

        if (t >= 1f)
        {
            scoreTimer = -1f;
            displayedScore = targetScore;
            UpdateScoreTextString(targetScore);
            ResetScoreVisuals();
        }
    }

    private void UpdateGoalCallout(float dt)
    {
        if (calloutTimer < 0f || goalCalloutText == null) return;

        calloutTimer += dt;
        float t = Mathf.Clamp01(calloutTimer / Mathf.Max(0.05f, goalCalloutDuration));

        float pop = t < 0.2f ? Mathf.Lerp(0.75f, 1.15f, t / 0.2f) : Mathf.Lerp(1.15f, 1.0f, (t - 0.2f) / 0.8f);
        goalCalloutText.rectTransform.localScale = Vector3.one * pop;
        goalCalloutText.rectTransform.anchoredPosition = calloutBaseAnchoredPos + new Vector2(0f, t * 18f);

        Color c = goalCalloutText.color;
        c.a = 1f - t * t;
        goalCalloutText.color = c;

        if (t >= 1f)
        {
            HideGoalCallout();
        }
    }

    private void UpdateLivesAnimation(float dt)
    {
        if (livesTimer < 0f || livesText == null) return;

        livesTimer += dt;
        float t = Mathf.Clamp01(livesTimer / Mathf.Max(0.01f, livesAnimDuration));

        float pulse = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.5f);
        float scaleFactor = Mathf.Lerp(1f, livesPulseScale, pulse);
        livesText.rectTransform.localScale = livesBaseScale * scaleFactor;

        float shakeX = Mathf.Sin(t * Mathf.PI * 6f) * (1f - t) * 10f;
        livesText.rectTransform.anchoredPosition = livesBaseAnchoredPos + new Vector2(shakeX, 0f);
        livesText.color = Color.Lerp(livesLostColor, livesBaseColor, t);

        if (t >= 1f)
        {
            livesTimer = -1f;
            ResetLivesVisuals();
        }
    }

    private void UpdateScoreTextString(int score)
    {
        if (scoreText != null)
        {
            scoreText.text = $"SCORE {score}";
        }
    }

    private void ResolveReferencesAndCacheBaselines()
    {
        if (hud == null) hud = FindFirstObjectByType<HUD>();

        if (scoreText == null || livesText == null)
        {
            Canvas canvas = FindFirstObjectByType<Canvas>();
            if (canvas != null)
            {
                if (scoreText == null)
                {
                    Transform st = canvas.transform.Find("ScoreText");
                    if (st != null) scoreText = st.GetComponent<TMP_Text>();
                }
                if (livesText == null)
                {
                    Transform lt = canvas.transform.Find("LivesText");
                    if (lt != null) livesText = lt.GetComponent<TMP_Text>();
                }
            }
        }

        if (!baselinesCached)
        {
            if (scoreText != null)
            {
                scoreBaseScale = Vector3.one;
                scoreBaseColor = Color.white;
            }
            if (livesText != null)
            {
                livesBaseScale = Vector3.one;
                livesBaseAnchoredPos = livesText.rectTransform.anchoredPosition;
                livesBaseColor = Color.white;
            }
            baselinesCached = true;
        }
    }

    private void EnsureGoalCalloutText()
    {
        if (goalCalloutText != null || scoreText == null) return;

        Transform parent = scoreText.transform.parent;
        Transform existing = parent.Find("GoalCalloutText");
        if (existing != null)
        {
            goalCalloutText = existing.GetComponent<TMP_Text>();
        }
        else
        {
            GameObject go = Instantiate(scoreText.gameObject, parent);
            go.name = "GoalCalloutText";
            goalCalloutText = go.GetComponent<TMP_Text>();
            goalCalloutText.fontSize = 30f;
            goalCalloutText.text = "";
            RectTransform rt = goalCalloutText.rectTransform;
            rt.anchoredPosition = scoreText.rectTransform.anchoredPosition + new Vector2(0f, -48f);
        }

        calloutBaseAnchoredPos = goalCalloutText.rectTransform.anchoredPosition;
        HideGoalCallout();
    }

    private void HideGoalCallout()
    {
        calloutTimer = -1f;
        if (goalCalloutText != null)
        {
            goalCalloutText.rectTransform.localScale = Vector3.one;
            goalCalloutText.rectTransform.anchoredPosition = calloutBaseAnchoredPos;
            goalCalloutText.gameObject.SetActive(false);
        }
    }

    private void ResetScoreVisuals()
    {
        if (scoreText == null) return;
        scoreText.rectTransform.localScale = scoreBaseScale;
        scoreText.color = scoreBaseColor;
    }

    private void ResetLivesVisuals()
    {
        if (livesText == null) return;
        livesText.rectTransform.localScale = livesBaseScale;
        livesText.rectTransform.anchoredPosition = livesBaseAnchoredPos;
        livesText.color = livesBaseColor;
    }
}
