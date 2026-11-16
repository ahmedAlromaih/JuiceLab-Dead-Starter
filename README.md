# SWE 402 — Game Development: Assignment 3 (Improving Game Feel)

## Student
- **Name:** Ahmed Alromaih
- **Student ID:** 202273060

---

## Run Instructions & Project Info
- **Unity Version:** `6000.3.2f1` (Unity 6.3)
- **Scene Paths:**
  - **Baseline (Unchanged):** `Assets/_Project/Scenes/Before.unity`
  - **Polished (With Football / Ronaldo CR7 Theme & Game-Feel Feedback):** `Assets/_Project/Scenes/After.unity`
  - *(Tip: In the Unity Editor top menu bar, click **`SWE402 → 1. Open Before.unity (Unpolished Baseline)`** or **`SWE402 → 2. Open After.unity (Ronaldo Football Edition) & Select Feedback`** to switch scenes in one click.)*
- **Controls & How to Play:**
  1. Open either `Before.unity` or `After.unity` in Unity `6000.3.2f1`.
  2. Set the **Game** view aspect ratio to **16:9** and press **Play**, then click inside the Game view to focus it.
  3. Move the **Ronaldo (`CR7 #7`) paddle** horizontally using the **Mouse**, **A / D**, or **Left / Right Arrow** keys. The **Football** launches automatically toward the **28 Goal Targets**.
  4. Scoring on a Goal Target destroys it and awards `+10` points; missing the football costs `1` life and relaunches the ball. Losing the final life resets lives (`3`) and score (`0`). Stop and restart Play mode for a fresh board of goals.
- **Disabling Camera Shake (Inspector Setting):**
  - In `Assets/_Project/Scenes/After.unity`, select the **`GameFeelFeedback`** GameObject in the Hierarchy.
  - On the **`Ball Trail And Camera Feedback`** component, under the **`Camera Shake (Inspector Toggleable)`** header, uncheck **`Enable Camera Shake`** (`enableCameraShake`). This immediately disables all camera shake while keeping the ball trail and life-loss visual cue active.

---

## Intended Feel
**Playful and Bouncy — Arcade Stadium Football Energy (Ronaldo CR7 Edition)** — Transforms the silent geometric baseline into a responsive, energetic football target challenge while keeping all core physics, colliders, speed, and level layout 100% identical. Every kick off Ronaldo's paddle, every goal target shattered, and every score increase responds immediately with elastic squash-and-stretch, color-matched goal-net particle bursts, combo-pitched stadium goal chimes, and `"GOAL! / SIUUU!"` HUD pops while keeping the spinning football and paddle bounds crisp and readable against the night-pitch backdrop.

---

## Five Feedback Improvements

| Improvement | Trigger | Implementation file/object | Purpose |
|---|---|---|---|
| **1. Brick impact effect** | `GameEvents.BrickDestroyed` (`ImpactInfo`) | `Assets/_Project/Scripts/Feedback/BrickImpactFeedback.cs` on `GameFeelFeedback` GameObject in `After.unity` | Spawns a pooled, color-matched directional goal-shatter particle burst and a brief elastic pop-and-shrink goal ghost at the destroyed goal brick's center (`info.Center`) that finishes cleanly without hierarchy pile-up. |
| **2. Reactive animation** | `GameEvents.BallHitPaddle`, `GameEvents.BallHitWall`, `GameEvents.BrickDestroyed` | `Assets/_Project/Scripts/Feedback/ReactiveCollisionFeedback.cs` + `FootballThemeVisuals.cs` animating `Paddle/Visual` (`RonaldoGraphic`) and `Ball/Visual` (`FootballGraphic`) | Applies damped spring squash-and-stretch (`1.26x` width, `0.68x` height), downward visual kick recoil (`0.14` units), edge-hit tilt, continuous football flight spin, and impact color flash strictly to the `Visual` child objects without altering any parent `Collider2D` or `Rigidbody2D`. |
| **3. Event-based audio** | `GameEvents.BallHitPaddle`, `GameEvents.BrickDestroyed`, `GameEvents.BallHitWall`, `GameEvents.BallLost` | `Assets/_Project/Scripts/Feedback/GameFeelAudioFeedback.cs` + WAV clips in `Assets/_Project/Audio/` (`PaddleHit.wav`, `BrickBreak.wav`, `WallHit.wav`, `BallLost.wav`) | Plays distinguishable football-themed arcade sounds: leather boot kick on paddle bounce, net swish + stadium goal chime on goal destruction (with ascending combo pitch `+0.06` per hit capped at `1.55x` and rapid-hit volume ducking), sideline board tap on wall hit, and a referee whistle blow on ball loss via a 6-voice `AudioSource` pool. |
| **4. Interface feedback** | `GameEvents.ScoreChanged`, `GameEvents.BrickDestroyed`, `GameEvents.LivesChanged` | `Assets/_Project/Scripts/Feedback/ScoreHudFeedback.cs` controlling `Canvas/ScoreText`, `Canvas/LivesText`, and `GoalCalloutText` via `HUD.ScoreHandledExternally` | Takes ownership of `HUD.ScoreHandledExternally`, smoothly rolls the score counter to the exact new value, punches `ScoreText` scale (`1.26x`–`1.42x`) with a golden highlight flash (`#FFE066`), pops a brief `"GOAL! +10"` / `"SIUUU! GOAL xN"` callout, and shakes/pulses `LivesText` in coral-red when a life is lost. |
| **5. Additional technique** | Continuous ball motion + `GameEvents.BrickDestroyed` & `GameEvents.BallLost` | `Assets/_Project/Scripts/Feedback/BallTrailAndCameraFeedback.cs` (`TrailRenderer` on `Ball/Visual`, `Main Camera` micro-shake, and `LifeLossFlashOverlay` on `Canvas`) | Adds a tapered motion trail behind the football (auto-cleared on respawn) to clarify trajectory, restrained directional camera shake (toggleable via `enableCameraShake` in the Inspector), and a red card / out-of-bounds screen flash on ball loss for muted-audio readability. |

---

## Playtest Observations and Revision
- **What the playtester noticed:**
  - The tester strongly preferred `After.unity` over `Before.unity`, noting that kicking the spinning football with the Ronaldo paddle, hearing the boot kick + rising goal chimes, and seeing the goal targets shatter with `"GOAL! / SIUUU!"` HUD feedback made the game feel much more alive and rewarding.
  - However, the tester observed two issues during fast consecutive goal hits at the top of the board:
    1. Our initial goal particle burst (`32` particles per goal brick) combined with a stronger brick camera shake (`0.15` intensity) created slight visual clutter when 3–4 goals shattered in rapid succession, making the football harder to track for a split second.
    2. When missing the football, the `TrailRenderer` briefly drew a straight line from the bottom `DeathZone` back up to the launch position when the ball teleported.
- **What was changed (Revision):**
  1. Reduced `particlesPerBurst` in `BrickImpactFeedback` from `32` to `18` and tightened `particleLifetime` to `0.42s`.
  2. Reduced `brickShakeIntensity` in `BallTrailAndCameraFeedback` from `0.15` to `0.065` (keeping stronger shake `0.18` only for `BallLost`).
  3. Added `ClearTrailAfterRespawnRoutine()` in `BallTrailAndCameraFeedback` to disable emission for one frame and call `trailRenderer.Clear()` on `GameEvents.BallLost`.
- **What was observed afterward:**
  - Rapid multi-goal combos remained punchy and celebratory while the spinning football and Ronaldo paddle stayed 100% crisp and readable at all times, and ball respawns after losing a life no longer left a trail streak across the pitch.

---

## Demonstration Video
- **Video Link:** `[TODO: Paste your 2–3 minute demonstration video link here (e.g., YouTube Unlisted / Google Drive / OneDrive with public view permissions)]`

---

## Asset / Tool Credits & AI Use Statement
- **Starter Project Credit:**
  - Adapted from [JuiceLab](https://github.com/serkoceyhan/JuiceLab) by Serkan Ceyhan under the MIT License (retained in [LICENSE](LICENSE) and [SOURCE.md](SOURCE.md)). Core gameplay scripts (`Ball`, `Paddle`, `Brick`, `DeathZone`, `LevelBuilder`, `GameManager`, `GameEvents`, `HUD`, `ImpactInfo`) and `Before.unity` were kept completely unchanged.
- **Audio & Visual Assets:**
  - `Assets/_Project/Sprites/Football.png`, `GoalBrick.png`, `GoalPostsOverlay.png`, `RonaldoPaddle.png`, and `StadiumPitch.png` were procedurally generated using a Swift `CoreGraphics` vector-drawing script (`2D` sprites rendered purely on visual children in `After.unity`).
  - `Assets/_Project/Audio/PaddleHit.wav` (football kick), `BrickBreak.wav` (net swish + goal chime), `WallHit.wav` (sideline thud), and `BallLost.wav` (referee whistle) were procedurally synthesized as 44.1 kHz 16-bit PCM WAV files using a Python `wave`/`math` synthesis script.
  - Particle textures and the `TrailRenderer` material are generated procedurally at runtime using Unity's built-in URP 2D / Sprite shaders (`Universal Render Pipeline/2D/Sprite-Unlit-Default` / `Sprites/Default`). No external third-party asset packs or upstream JuiceLab modules were imported.
- **AI Use Statement:**
  - **Tools Used:** Google Antigravity (Gemini) coding assistant.
  - **What AI Helped Produce:** Assisted with creating the five event-driven C# feedback components (`BrickImpactFeedback.cs`, `ReactiveCollisionFeedback.cs`, `GameFeelAudioFeedback.cs`, `ScoreHudFeedback.cs`, `BallTrailAndCameraFeedback.cs`), the visual theme component (`FootballThemeVisuals.cs`), the Swift CoreGraphics vector sprite generator, the Python PCM `.wav` sound synthesizer, and the README documentation.
  - **How Output Was Tested and Revised:** Every component was tested in Unity `6000.3.2f1` across both `Before.unity` and `After.unity`. We verified that `Before.unity` remained untouched, confirmed that `Paddle.Width` (`3.0`), `Ball` collider radius (`0.25` world), and `Brick` bounds (`1.8 x 0.7`) remained identical, tested rapid collisions to verify zero transform drift on `Paddle/Visual` and `Ball/Visual`, verified `HUD.ScoreHandledExternally` ownership handoff, tested muted-audio readability, and tuned particle count (`32 → 18`), brick camera shake (`0.15 → 0.065`), and trail clearing on ball respawn based on playtesting.
