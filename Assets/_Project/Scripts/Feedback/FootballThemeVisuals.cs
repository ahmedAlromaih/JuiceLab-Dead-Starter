using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// Skins the After.unity scene with the Football / Ronaldo CR7 / Goal Targets theme
/// purely at the visual presentation layer without modifying any gameplay scripts,
/// colliders, Rigidbody2D physics, level layout, or Before.unity.
/// </summary>
public class FootballThemeVisuals : MonoBehaviour
{
    [Header("Football Theme Sprites (Assets/_Project/Sprites)")]
    [Tooltip("Soccer ball sprite applied to Ball/Visual.")]
    [SerializeField] private Sprite footballSprite;

    [Tooltip("Ronaldo CR7 #7 paddle sprite applied to Paddle/Visual.")]
    [SerializeField] private Sprite ronaldoPaddleSprite;

    [Tooltip("Goal net sprite applied to each Brick spawned by LevelBuilder.")]
    [SerializeField] private Sprite goalNetSprite;

    [Tooltip("Bright white goalposts & crossbar overlay sprite placed on each Goal Brick.")]
    [SerializeField] private Sprite goalPostsOverlaySprite;

    [Tooltip("Night stadium football pitch backdrop placed behind the playfield.")]
    [SerializeField] private Sprite stadiumPitchSprite;

    [Header("Visual Settings")]
    [Tooltip("Rotation speed multiplier for the spinning football visual while in flight.")]
    [SerializeField] private float ballSpinSpeed = 380f;

    [SerializeField] private bool showStadiumPitchBackdrop = true;

    private Transform ballSpinTransform;
    private Rigidbody2D ballRb;

    private void Awake()
    {
        EnsureSpritesLoaded();
    }

    private void Start()
    {
        EnsureSpritesLoaded();
        ApplyBallAndPaddleTheme();
        ApplyStadiumPitchBackdrop();
        StartCoroutine(SkinBricksAfterLevelBuild());
    }

    private void Update()
    {
        // Spin the inner football graphic continuously based on ball velocity
        if (ballSpinTransform != null && ballRb != null)
        {
            Vector2 vel = ballRb.linearVelocity;
            float spinDir = Mathf.Abs(vel.x) > 0.2f ? -Mathf.Sign(vel.x) : -1f;
            float speedFactor = vel.magnitude / 12f;
            ballSpinTransform.Rotate(0f, 0f, spinDir * ballSpinSpeed * speedFactor * Time.deltaTime);
        }
    }

    private void EnsureSpritesLoaded()
    {
        if (footballSprite == null) footballSprite = LoadSpriteFromProject("Football.png", 256f);
        if (ronaldoPaddleSprite == null) ronaldoPaddleSprite = LoadSpriteFromProject("RonaldoPaddle.png", 200f);
        if (goalNetSprite == null) goalNetSprite = LoadSpriteFromProject("GoalBrick.png", 200f);
        if (goalPostsOverlaySprite == null) goalPostsOverlaySprite = LoadSpriteFromProject("GoalPostsOverlay.png", 200f);
        if (stadiumPitchSprite == null) stadiumPitchSprite = LoadSpriteFromProject("StadiumPitch.png", 100f);
    }

    private static Sprite LoadSpriteFromProject(string fileName, float ppu)
    {
        string path = Path.Combine(Application.dataPath, "_Project/Sprites", fileName);
        if (!File.Exists(path)) return null;

        byte[] bytes = File.ReadAllBytes(path);
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        if (!tex.LoadImage(bytes)) return null;
        return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu);
    }

    private void ApplyBallAndPaddleTheme()
    {
        // 1. Skin Ball/Visual as a spinning Football
        Ball ball = FindFirstObjectByType<Ball>();
        if (ball != null && footballSprite != null)
        {
            ballRb = ball.GetComponent<Rigidbody2D>();
            Transform ballVisual = ball.transform.Find("Visual");
            if (ballVisual != null)
            {
                SpriteRenderer baseSr = ballVisual.GetComponent<SpriteRenderer>();
                if (baseSr != null) baseSr.enabled = false;

                Transform existing = ballVisual.Find("FootballGraphic");
                GameObject footballObj = existing != null ? existing.gameObject : new GameObject("FootballGraphic");
                footballObj.transform.SetParent(ballVisual, false);
                footballObj.transform.localPosition = Vector3.zero;
                footballObj.transform.localRotation = Quaternion.identity;

                SpriteRenderer sr = footballObj.GetComponent<SpriteRenderer>();
                if (sr == null) sr = footballObj.AddComponent<SpriteRenderer>();
                sr.sprite = footballSprite;
                sr.sortingOrder = 5;

                // Fit exact 1x1 local unit of Ball/Visual so world diameter remains 0.5
                Vector2 bounds = footballSprite.bounds.size;
                footballObj.transform.localScale = new Vector3(
                    1.06f / Mathf.Max(0.01f, bounds.x),
                    1.06f / Mathf.Max(0.01f, bounds.y),
                    1f);

                ballSpinTransform = footballObj.transform;
            }
        }

        // 2. Skin Paddle/Visual as Ronaldo CR7 #7
        Paddle paddle = FindFirstObjectByType<Paddle>();
        if (paddle != null && ronaldoPaddleSprite != null)
        {
            Transform paddleVisual = paddle.transform.Find("Visual");
            if (paddleVisual != null)
            {
                SpriteRenderer baseSr = paddleVisual.GetComponent<SpriteRenderer>();
                if (baseSr != null) baseSr.enabled = false;

                Transform existing = paddleVisual.Find("RonaldoGraphic");
                GameObject ronaldoObj = existing != null ? existing.gameObject : new GameObject("RonaldoGraphic");
                ronaldoObj.transform.SetParent(paddleVisual, false);
                ronaldoObj.transform.localPosition = Vector3.zero;
                ronaldoObj.transform.localRotation = Quaternion.identity;

                SpriteRenderer sr = ronaldoObj.GetComponent<SpriteRenderer>();
                if (sr == null) sr = ronaldoObj.AddComponent<SpriteRenderer>();
                sr.sprite = ronaldoPaddleSprite;
                sr.sortingOrder = 4;

                // Fit exact 1x1 local unit inside Paddle (which has scale 3.0 x 0.5)
                Vector2 bounds = ronaldoPaddleSprite.bounds.size;
                ronaldoObj.transform.localScale = new Vector3(
                    1.0f / Mathf.Max(0.01f, bounds.x),
                    1.0f / Mathf.Max(0.01f, bounds.y),
                    1f);
            }
        }
    }

    private IEnumerator SkinBricksAfterLevelBuild()
    {
        // Wait one frame if LevelBuilder has not spawned bricks yet
        LevelBuilder builder = FindFirstObjectByType<LevelBuilder>();
        if (builder != null && builder.transform.childCount == 0)
        {
            yield return null;
        }

        Brick[] bricks = FindObjectsByType<Brick>(FindObjectsSortMode.None);
        foreach (Brick brick in bricks)
        {
            SkinSingleBrickAsGoal(brick);
        }
    }

    private void SkinSingleBrickAsGoal(Brick brick)
    {
        if (brick == null || goalNetSprite == null) return;
        if (brick.transform.Find("GoalNetVisual") != null) return;

        SpriteRenderer rootSr = brick.GetComponent<SpriteRenderer>();
        Color rowColor = rootSr != null ? rootSr.color : Color.white;
        rowColor.a = 1f;

        if (rootSr != null)
        {
            // Keep rootSr color and bounds intact for Brick.TakeHit(), but hide its plain rectangle mesh
            // by using a child renderer with unstretched aspect ratio
            rootSr.color = new Color(rowColor.r, rowColor.g, rowColor.b, 0.01f);
        }

        // Goal Net child (tinted by row color)
        GameObject netObj = new GameObject("GoalNetVisual");
        netObj.transform.SetParent(brick.transform, false);
        netObj.transform.localPosition = Vector3.zero;

        SpriteRenderer netSr = netObj.AddComponent<SpriteRenderer>();
        netSr.sprite = goalNetSprite;
        netSr.color = Color.Lerp(rowColor, Color.white, 0.15f);
        netSr.sortingOrder = 2;

        Vector2 netBounds = goalNetSprite.bounds.size;
        netObj.transform.localScale = new Vector3(
            1.0f / Mathf.Max(0.01f, netBounds.x),
            1.0f / Mathf.Max(0.01f, netBounds.y),
            1f);

        // White Goalposts & Crossbar overlay child
        if (goalPostsOverlaySprite != null)
        {
            GameObject postsObj = new GameObject("GoalPostsVisual");
            postsObj.transform.SetParent(brick.transform, false);
            postsObj.transform.localPosition = Vector3.zero;

            SpriteRenderer postsSr = postsObj.AddComponent<SpriteRenderer>();
            postsSr.sprite = goalPostsOverlaySprite;
            postsSr.color = Color.white;
            postsSr.sortingOrder = 3;

            Vector2 postBounds = goalPostsOverlaySprite.bounds.size;
            postsObj.transform.localScale = new Vector3(
                1.0f / Mathf.Max(0.01f, postBounds.x),
                1.0f / Mathf.Max(0.01f, postBounds.y),
                1f);
        }
    }

    private void ApplyStadiumPitchBackdrop()
    {
        if (!showStadiumPitchBackdrop || stadiumPitchSprite == null) return;
        if (transform.Find("StadiumPitchBackdrop") != null) return;

        GameObject pitchObj = new GameObject("StadiumPitchBackdrop");
        pitchObj.transform.SetParent(transform, false);
        pitchObj.transform.position = new Vector3(0f, -0.5f, 5f);

        SpriteRenderer sr = pitchObj.AddComponent<SpriteRenderer>();
        sr.sprite = stadiumPitchSprite;
        sr.sortingOrder = -20;

        Vector2 bounds = stadiumPitchSprite.bounds.size;
        // Playfield between LeftWall (-8.25) and RightWall (+8.2) is ~15.2 wide x 11.5 tall
        pitchObj.transform.localScale = new Vector3(
            15.2f / Mathf.Max(0.01f, bounds.x),
            11.5f / Mathf.Max(0.01f, bounds.y),
            1f);
    }
}
