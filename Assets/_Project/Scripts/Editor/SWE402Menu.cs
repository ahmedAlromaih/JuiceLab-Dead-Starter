#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor utility menu and auto-verifier for After.unity.
/// Ensures GameFeelFeedback has all five feedback improvements plus FootballThemeVisuals
/// automatically attached whenever After.unity is active.
/// </summary>
[InitializeOnLoad]
public static class SWE402Menu
{
    private const string BeforeScenePath = "Assets/_Project/Scenes/Before.unity";
    private const string AfterScenePath = "Assets/_Project/Scenes/After.unity";

    static SWE402Menu()
    {
        EditorApplication.delayCall += EnsureAfterSceneComponentsIfOpen;
    }

    private static void EnsureAfterSceneComponentsIfOpen()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Scene active = SceneManager.GetActiveScene();
        if (active.IsValid() && active.name == "After")
        {
            EnsureFeedbackObjectInActiveScene();
        }
    }

    [MenuItem("SWE402/1. Open Before.unity (Unpolished Baseline)", false, 10)]
    public static void OpenBeforeScene()
    {
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
            return;
        }

        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            EditorSceneManager.OpenScene(BeforeScenePath, OpenSceneMode.Single);
        }
    }

    [MenuItem("SWE402/2. Open After.unity (Ronaldo Football Edition) & Select Feedback", false, 11)]
    public static void OpenAfterSceneAndSelectFeedback()
    {
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
            return;
        }

        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            EditorSceneManager.OpenScene(AfterScenePath, OpenSceneMode.Single);
            EnsureFeedbackObjectInActiveScene();
            GameObject feedbackObj = GameObject.Find("GameFeelFeedback");
            if (feedbackObj != null)
            {
                Selection.activeGameObject = feedbackObj;
                EditorGUIUtility.PingObject(feedbackObj);
            }
        }
    }

    private static void EnsureFeedbackObjectInActiveScene()
    {
        GameObject feedbackObj = GameObject.Find("GameFeelFeedback");
        if (feedbackObj == null)
        {
            feedbackObj = new GameObject("GameFeelFeedback");
        }

        bool changed = false;
        if (feedbackObj.GetComponent<FootballThemeVisuals>() == null)
        {
            feedbackObj.AddComponent<FootballThemeVisuals>();
            changed = true;
        }
        if (feedbackObj.GetComponent<BrickImpactFeedback>() == null)
        {
            feedbackObj.AddComponent<BrickImpactFeedback>();
            changed = true;
        }
        if (feedbackObj.GetComponent<ReactiveCollisionFeedback>() == null)
        {
            feedbackObj.AddComponent<ReactiveCollisionFeedback>();
            changed = true;
        }
        if (feedbackObj.GetComponent<GameFeelAudioFeedback>() == null)
        {
            feedbackObj.AddComponent<GameFeelAudioFeedback>();
            changed = true;
        }
        if (feedbackObj.GetComponent<ScoreHudFeedback>() == null)
        {
            feedbackObj.AddComponent<ScoreHudFeedback>();
            changed = true;
        }
        if (feedbackObj.GetComponent<BallTrailAndCameraFeedback>() == null)
        {
            feedbackObj.AddComponent<BallTrailAndCameraFeedback>();
            changed = true;
        }

        if (changed && !EditorApplication.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }
    }
}
#endif
