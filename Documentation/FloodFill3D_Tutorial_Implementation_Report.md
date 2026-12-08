# Flood Fill 3D — Tutorial Implementation Report

Implemented 3 December 2026, against the current renamed project. The pre-tutorial audit was read and the gameplay, save, input, UI, power-up, economy and achievement source was checked before integration.

## Delivered behavior

New installations enter **Full Grid / Easy / Level 1** directly. Initial onboarding uses the first six real numbered identities, `0_0_1`–`0_0_6`, and cannot be exited through Home, Levels, Custom or Main Menu navigation. Pause, Resume and Settings remain available. When the Level 6 result is ready, onboarding completion is saved and its navigation restrictions are released. The result offers all four normal controls: Next Level, Replay, Home and Levels. Next Level starts ordinary Full Grid / Easy / Level 7. Later launches open the normal menu.

Existing installations are migrated without forced onboarding. Existing numbered definitions, wallet, inventory, achievements and Continue data are preserved. How to Play contains six lesson links for voluntary practice. Ordinary starts/replays from Levels do **not** activate guidance, even on levels 1–6.

All artwork is reused. No texture, sprite, procedural panel graphic, icon, particle effect or new shader was generated. The authored guidance prefab uses existing panel/button sprites, the imported touch-hand sprite, TMP font, existing palette emphasis and the existing power-up outline renderer.

## Architecture

Runtime code is organized under `Assets/FloodFill/Scripts/ThreeD/Tutorial/`:

| File | Responsibility |
|---|---|
| `TutorialModels.cs` | Versioned checkpoint/profile models, pre-Awake profile evidence capture, durable startup intent, recovery reconciliation and authoritative tutorial availability policy. |
| `TutorialConfiguration.cs` | Versioned six-lesson asset, explicit shell color maps, targets, instruction/semantic-step overrides, saved solution witnesses and compatible goals. Builds normal numbered definitions through the existing graph/trace/budget APIs. |
| `TutorialManager.cs` | Startup routing, semantic lesson state, committed-action advancement, demonstration receipts, practice lifecycle, reminders and tutorial-only inactivity coordination. |
| `TutorialPresenter.cs` | Authored panel/text/hand presentation, fades/pulses, actual control/world target projection and responsive placement. No procedural graphics. |
| `TutorialNavigationGate.cs` | Scoped CanvasGroup ownership for navigation that would bypass initial onboarding; restores original values when released. |
| `TutorialLessonLinks.cs` | Authored How to Play lesson buttons. |
| `GameManager.Tutorial.cs` | Minimal gameplay adapter, explicit current gameplay context, readiness, checkpoint integration and practice-session detachment. |
| `MobileUI.Tutorial.cs` | HUD entry, lesson replay, actual UI target references, solver-busy inspection and return navigation. |

`GameManager.GameplayContext` distinguishes onboarding, practice, ordinary numbered play, custom play and development testing. Tutorial activation requires an explicit onboarding/practice checkpoint context; level number alone never enables it.

The normal board, region recolor, solver, camera, Undo, scoring, goal tracker, inventory, economy and achievement engine remain the authorities. There is no second gameplay engine or permanent tutorial campaign.

## Teaching boards and sequences

The asset is `Assets/FloodFill/Resources/FloodTutorial.asset`. Each layout has exactly **56 occupied positions** in a **4×4×4 hollow shell**, the existing six-entry palette, normal numbered seed and normal Easy allowance calculation. Interior positions are `-1` in the serialized 64-position color map.

Logical indices use `x + 4*(y + 4*z)`. The primary visible normal target is index **60**, `(0,3,3)`. Swap/Blast use index **61**, `(1,3,3)`.

| Level | Authored layout and initial witness | Mandatory sequence |
|---|---|---|
| 1 | Shell stripes by x: green, purple, yellow, orange. Initial witness: region 0 → purple → yellow → orange, 3 moves. | Acknowledge objective; choose purple; recolor target 60; select yellow and merge at target 60; acknowledge move/coverage explanations; perform manual orbit, pan and zoom; independently finish. |
| 2 | x=0 and x=2 green; x=1 purple; x=3 orange. Initial witness: region 1 → green, then region 0 → orange, 2 moves. | Acknowledge Swap; select Swap, green and target 61. The single recolor bridges the two green groups. Commit the free use, then finish independently. |
| 3 | Same four-stripe shell as Level 1; 3-move initial witness. | Acknowledge Hint; request the free recommendation; reveal a selectable target with a validated fitting continuation; manually follow its suggested color/region; independently finish. |
| 4 | Same four-stripe shell; 3-move initial witness. | Acknowledge Blast; select Blast, green and target 61. Execute the existing center-and-occupied-face-neighbors edit; independently finish. No assumption of seven occupied targets. |
| 5 | Same four-stripe shell; 3-move initial witness. | Acknowledge Undo; recolor target 60 to purple; use free Undo; wait for the durable restoration and camera/reverse presentation to finish; independently finish. |
| 6 | Same four-stripe shell; 3-move initial witness. | Acknowledge the optional solver introduction and acquisition explanation; solve independently. A zero-stock informational solver control grants nothing and opens no purchase flow. |

For these small initial graphs, the current Easy allowances are **9** for the 3-move witnesses and **8** for Level 2's 2-move witness, including normal cross-difficulty ordering. These are computed by the existing balance code, not hardcoded tutorial budgets.

Each board has compatible Move Saver, Final Color and Limited Color Usage goals. Their definitions use the actual witness's final color and the calculated allowance. The editor setup validates the initial graph/witness/goals. Runtime verification separately executes the mandatory edits/Undo/hint through actual gameplay and validates a fitting winning continuation afterward.

Fresh onboarding publishes each teaching definition through immutable `SessionPersistence.SaveLevel`. It does not replace an existing file. Practice restores the teaching asset through the normal manager without publishing it over the player's saved definitions. Ordinary replays use the saved numbered definition and have no tutorial context.

## Startup and migration

`TutorialStartup.Capture` runs at `BeforeSceneLoad`, before UI/service Awake methods can create profile headers. It captures evidence from primary/backup inventory, achievements and session files, the numbered-definition directory, progression and legacy preferences. Unreadable existing evidence is treated as an existing installation, not a fresh one.

For a genuinely new installation, a tutorial launch intent is immediately stored in the existing inventory/profile store. This closes the gap where a process could otherwise exit after services created files but before onboarding was marked started. Normal inventory and wallet initialization still run once through their existing services.

Routing waits for `MobileUI.IsBuilt` and `GameManager.IsReady`. A valid unfinished onboarding session automatically enters Continue/HUD. A committed terminal checkpoint resumes its next lesson or final completion. Existing profiles without tutorial metadata receive migrated/completed status and retain normal menu behavior.

Unsupported tutorial versions or unreadable tutorial sessions are preserved. A non-skippable recovery instruction offers **Restart Lesson**; confirmation archives the original session/backup before starting that lesson again. The recovery hold prevents lifecycle saves from silently replacing the unsupported file. This explicit recovery branch was source-reviewed; exhaustive malformed-file variants were not runtime-tested.

## Demonstration allowances and input

Each new regular power-up has one successful free demonstration receipt per tutorial attempt. The state stores a consumed mask, attempt ID and semantic step. Invalid edits, cancelled targeting and failed hints do not consume it.

Swap/Blast advance before the post-action checkpoint is constructed. Hint advances when the recommendation is successfully presented, then separately requires the manual follow-up move. Undo writes the restored board and tutorial receipt before presentation, and advances beyond `undo-wait` only when restoration presentation finishes. A cold restore of the committed Undo state does not replay or charge the action.

The inventory journal's existing `free` transaction path writes the checkpoint without adding/removing permanent stock. Free demonstrations therefore work at zero and maximum permanent stock. Initial onboarding returns to ordinary stock/purchase rules after the demonstration. The UI shows FREE for the required demonstration.

Practice uses a temporary stock copy for optional regular power-up use; its mandatory demonstration is still separately free. Practice never deducts real inventory or opens acquisition flows to mutate the wallet. Practice completion, score and achievements do not persist.

Availability checks combine tutorial policy inside controller/manager logic and live button refreshes. Restricted controls cannot become usable merely because an unrelated UI refresh runs. Required normal targets/colors are gated, and a normal recolor cannot substitute for a required direct power edit. Camera gestures remain available.

Manual camera methods emit tutorial activity/gesture observations; automatic framing, focus and Undo camera return do not count. Gesture steps require accumulated meaningful input. Zoom counts only when distance actually changes.

## Inactivity and presentation

Configured defaults are 6 seconds for mandatory reminders, 15 seconds for independent guidance, 12 seconds for repeat cooldown and 45 seconds for an optional solver suggestion. Hand/fade durations are also configurable.

The inactivity update exits immediately when no explicit tutorial is active. It excludes loading/reveal, reading, pause/settings, goals, focus loss, targeting/execution, hint calculation/presentation, Undo, solver work/development testing and terminal presentation. Manual activity rebases timing and invalidates advisory guidance. Mandatory reminders point back to the required action instead of starting an unrelated search.

Independent advice uses a **neutral tutorial guidance purpose** in the existing HintService/presenter path. It does not execute a move, consume inventory/currency, mark development testing, record paid hint usage/following or touch advertisement counters. Existing cancellation/revision/visibility checks reject stale requests. Already displayed/calculating advice prevents repeated requests; the hint service's gate remains in use.

The Level 6 solver suggestion additionally requires sustained struggle/idle evidence. It does not activate the solver or grant stock. Legitimately owned player solvers retain their existing confirmation, payment, validated playback and restricted outcome policy. Ads are explicitly described as planned, not functional.

The authored guidance root sits within Canvas/SafeArea and uses UIFit. Instruction cards respond to actual control RectTransforms; hand guidance follows UI/world projections. Independent guidance backgrounds do not intercept world input. Existing control colors, sprites and scales are not replaced by tutorial styling.

Achievement and content notifications are displayed only on the main menu or a settled victory screen after onboarding. Gameplay, tutorial guidance, other screens and the covered startup reveal defer them without acknowledging them. Unseen achievement tiers are restored from saved progress; content-unlock notices retain their catalog IDs and generic content messages use a durable profile-scoped pending list. Bounded achievement queue overflow is refilled rather than dropped. Only completion or explicit dismissal acknowledges a banner; inspecting achievement rewards does not consume pending banners. Instructional reading, mandatory hint calculation/focus and committed teaching-action presentation use a separate timer hold, leaving existing pause ownership intact.

## Persistence and practice isolation

`SessionSaveData` now contains the versioned tutorial payload: context/status, definition version, numbered lesson, semantic step, completed steps, introduced controls, consumed demonstration mask, attempt identity, hint-following target/color data and pending transition.

Install-wide initialized/migrated/completed status and launch/transition intent live inside the **existing inventory/profile store**, not a separate tutorial gameplay-save file. The same complete session object is carried by the inventory transaction journal. Ordinary session writes now flush a temporary file and atomically replace the primary with backup; loading can recover a supported backup without deleting unsupported primary evidence.

The ordering is logical action → next step/receipt → complete checkpoint → durable journal/session → presentation. Completed paid/free actions are never re-executed just to recreate guidance. Targeting and unfinished calculations restart presentation from the uncommitted step. Palette-only selection retains the existing debounce; accepted board actions checkpoint immediately.

Practice session writes are suppressed at the persistence boundary, and practice checkpoints are excluded from economy/achievement recovery. Initial onboarding alone records ordinary numbered completion/rewards. Exiting practice explicitly detaches its gameplay session before clearing context, preventing a later pause/quit/destroy save from overwriting the real Continue file. Terminal practice navigation also preserves that file.

Lifecycle callbacks remain best-effort. Atomic replacement, a launch intent and transaction receipts protect committed states; this does not promise recovery of an uncommitted input or every possible OS/filesystem failure.

## Economy and achievement integration

No economy values, star formulas, difficulty thresholds or unrelated unlock rules changed. Initial onboarding uses configured eligible rewards and normal reward deduplication. Goals remain optional. Cyan indicators remain goal UI, not a new currency. Victory reward labels now display committed payouts, as described below.

Achievement tracking is locked throughout onboarding and practice. Teaching moves, power-up demonstrations, play time, goals and wins create no achievement attempts or receipts. Recovery rejects tutorial checkpoints even when an older save contains an eligible attempt. Historical import excludes the six onboarding clears so they cannot unlock achievements later. Tracking starts with ordinary play after onboarding; a manual Level 7 win can unlock First Steps. Tutorial campaign progress, level rewards and the starter solver grant are unchanged.

Player Auto Solver retains its separate one-star/restricted policy. Development solver policies remain distinct. No ad SDK, fake callback, shop, currency or permanent solver grant was added.

## Editor tools and setup

Open **Tools → Flood Fill → Tutorial → Tutorial Menu**. It exposes lesson layouts/targets/witnesses/goals, introductions, semantic instruction/order overrides, timings and animation settings, validation and read-only live checkpoint inspection. It provides disposable profile creation, selected lesson practice launch, zero-inventory fixtures, forced reminders, checkpoint/resume and isolated test reset. Development launch/reset operations require the existing isolated-profile root.

Use **Create Fresh Disposable Profile** before entering Play Mode to test first launch. The menu clears memory caches without initializing progression first, so profile evidence remains genuinely fresh. Use **Return to Real Profile** outside Play Mode afterward. No real Data/Reset All command is invoked.

The authored additions are already installed; **no manual scene wiring or prefab creation is required**. Configuration and visual tuning are optional. Semantic override edits should be validated and exercised through the live lesson verification before release.

Created assets:

- `Assets/FloodFill/Resources/FloodTutorial.asset` and metadata.
- `Assets/FloodFill/Prefabs/UI/TutorialGuidance.prefab` and metadata.

Modified authored assets:

- `Assets/FloodFill/Prefabs/UI/FloodFillCanvas.prefab`: guidance instance and scoped navigation gates.
- `Assets/FloodFill/Prefabs/UI/HowToPlay.prefab`: corrected region-rule text and six practice links.

No scene, balance, economy, palette, voxel material, procedural generation asset or image asset was regenerated.

## Modified existing code

- `Gameplay/GameManager.cs`: readiness, tutorial action hooks, teaching-definition load boundary, timer hold, practice completion guards and tutorial checkpoint capture/restore.
- `Persistence/SessionPersistence.cs`: payload, practice write exclusion, atomic primary/backup handling and profile reconciliation.
- `PowerUps/GameManager.PowerUps.cs`, `GameManager.Undo.cs`, `PowerUpController.cs`, `PowerUpInventory.cs`, `PowerUpBar.cs`, `UndoButton.cs`: authoritative visibility/availability, journaled free use, neutral guidance and stock display.
- `Camera/OrbitCameraController.cs`: manual gesture observation.
- `Goals/GameManager.Goals.cs`: restore teaching goal state with the saved tutorial.
- `Achievements/Core/AchievementModels.cs`, `AchievementEngine.cs`, `Runtime/GameManager.Achievements.cs`, `AchievementService.cs`: demonstration provenance and practice exclusion.
- `Achievements/UI/AchievementNotifications.cs`: scoped queue deferral.
- `Economy/Runtime/EconomyService.cs`: practice checkpoint exclusion.
- `UI/Mobile/MobileUI.cs`, `MobileUIBindings.cs`, `MobileUI.AutoSolver.cs`: routing/navigation and zero-stock solver introduction.
- `UI/Results/VictoryPopup.cs`: final tutorial action label.
- `Progression/LevelProgression.cs`: Editor-only cache clearing without creating a profile.

Editor files under `Assets/FloodFill/Editor/Tutorial/`: `TutorialMenu`, `TutorialSetup`, `TutorialVerification`, `TutorialRecoveryVerification`, `TutorialRegressionVerification`. Setup authors normal Unity UI components using imported sprites; it does not manufacture artwork.

## Verification actually executed

All Unity work used `/tmp/FloodLevelVerify` and disposable profiles under its `UserSettings/FloodEconomyTests`. Real player saves were not reset or used as fixtures.

| Executed check | Result |
|---|---|
| Six-lesson live gameplay harness | **173 checks passed**: fresh routing, shell geometry, progressive controls, intended normal moves, real Swap/Blast targeting, invalid/cancelled uses, zero/max stock fixtures, real hint presentation/following, Undo restoration, fitting continuations, eligible achievement completion, excluded paid-use statistics, normal rewards, duplicate recovery, committed resume, practice isolation, ordinary Continue and completion persistence. |
| Cold recovery and onboarding inactivity | **9 checks passed**: fresh process restores a committed Level 2 demonstration/step from a supported backup after primary corruption; paused time excludes guidance; neutral automatic advice changes no moves/inventory/paid statistics; manual input cancels it; mandatory reminders do not request unrelated hints. |
| Migration / paid hints / ordinary and practice idle / unfinished-practice exit | **9 checks passed**: existing wallet/stock/progression retained; no forced onboarding; normal paid Hint still charges and records a paid use; ordinary gameplay never starts idle guidance; explicit How to Play practice does; exiting unfinished practice preserves real Continue through a subsequent checkpoint. |
| Existing `ResultTimingVerification` | **42 checks passed**, including real player Auto Solver and manual wins/losses, final wave, win celebration, delayed result reveal and readiness reset. |
| Existing Game Balance editor regression | Passed authoritative configuration, editor Undo, comparison calculations and unchanged disposable player-file checks. |
| Android/iOS production script compilation | **Passed for Android and iOS** (65 compiled assemblies per target in the final run). This is script compilation, not signed builds or device execution. |

Logs/results are under `/tmp/FloodTutorial*.log`, `/tmp/FloodTutorialVerification.txt`, `/tmp/FloodTutorialRecovery0.txt`, `/tmp/FloodTutorialRecovery1.txt`, `/tmp/FloodResultTimingVerification.txt`, `/tmp/FloodBalanceEditorVerification.txt` and `/tmp/FloodBalancePlayerCompilation.txt`. Verification sources remain in the project for repeatable runs. The lesson harness keeps tutorial achievement tracking locked and explicitly enables only its disposable post-onboarding ordinary attempt because the existing batch-mode guard otherwise excludes automated attempts.

## Remaining verification limits

- No physical mobile build/device test, touch usability review, signed store build or advertisement completion was performed.
- No claim of exhaustive process-kill testing at every instruction, filesystem write, animation or OS suspension boundary is made. Committed resume and backup recovery were exercised; other boundaries were integrated/source-reviewed.
- Automated camera tests call the actual camera input methods; they do not substitute for real two-finger gesture testing.
- Safe-area/UIFit/target positioning are wired, but all device aspect ratios, notches, text localization and final visual polish still need on-device review.
- The explicit unsupported-session restart/archive UI and arbitrary future configuration/version migrations need further destructive-fixture testing. Unsupported data is preserved rather than silently upgraded.
- Designer changes to layouts, targets, step overrides, power move costs or balance require repeating witness and live-route validation. The shipped six routes were exercised.

## Reset All startup correction

The reported Reset All failure was caused by `DataMenu.ResetActiveProfile` calling `LevelProgression.Reload` after deleting preferences. Reload recreated a default catalog before first-launch evidence was captured, so the empty reset installation was classified as an existing player and migrated past onboarding.

Reset now clears only the progression memory cache and writes an explicit, profile-scoped fresh-onboarding intent. Startup honors that intent even if inspectors or services recreate default catalog/wallet headers before Play. It removes the reset marker only after the onboarding launch intent is durably stored. Existing profiles without an explicit reset retain the normal migration behavior.

The actual reset verification was updated to reproduce recreated catalog/wallet headers and require Level 1 onboarding instead of the obsolete Main Menu expectation. **24 checks passed** in a disposable project using the current scene, covering repeated reset, old data removal, starting balances/stock, preserved unrelated files, explicit intent lifecycle, new tutorial checkpoint, fresh unlocks and the Play Mode reset guard. No real player reset was invoked during verification.

## Updated tutorial presentation and Editor playback

The current teaching configuration is **version 2**. Each lesson now uses a distinct color arrangement: Level 1 green/purple/yellow/orange; Level 2 blue/cyan/blue/yellow; Level 3 yellow/orange/blue/cyan; Level 4 purple/yellow/cyan/blue; Level 5 orange/blue/green/yellow; Level 6 cyan/green/purple/blue. Swap demonstrates blue, Blast demonstrates purple, and Undo asks for cyan, which is absent from its initial board. Instruction colors come from the lesson data. The original configuration is retained in `FloodTutorialLegacy.asset` so unfinished version-1 checkpoints and existing immutable teaching definitions keep their compatible targets/goals. New launches and isolated Editor tutorial runs use version 2.

During tutorials, PowerUpBar keeps the authored horizontal layout group responsive and reserves all three slots. Unintroduced controls remain in the layout but are invisible and non-interactive through CanvasGroups. Original visibility and interaction properties are restored when guidance releases ownership. FREE labels have sufficient width and do not wrap; ordinary quantity styling is restored afterward.

Moves and coverage explanations now use a pulsing white Outline on their existing HUD graphics. The hand is suppressed for these informational targets. Original outline settings are restored when the explanation closes. No new artwork was generated. The user's existing guidance-prefab placement edits were preserved.

The Editor commands are now **Tools → Flood Fill → Tutorial → Play Tutorial** and **Tools → Flood Fill → Tutorial → Tutorial Menu**. Play Tutorial starts the complete six-lesson onboarding sequence in a new disposable profile, regardless of the selected real profile's progress or onboarding status. It also supports restarting an already playing tutorial. Stopping Play restores the previous profile selection and removes only the disposable profile. Existing scenes are not rewritten.

Verification: **196 live lesson checks passed**, including normal button widths, white informational highlights without a hand, all six varied routes, and the absent-color Undo action. **11 Editor Play Tutorial checks passed**, including prior-completion bypass, repeat launch while playing, restored profile selection and byte-identical original campaign, inventory/wallet/onboarding data and Continue file. Cold resume passed its 9 checks. Android and iOS production scripts compiled successfully. Physical mobile interaction and visual review remain device-test work.

### Stronger HUD information emphasis

Increased the information-outline width from 4 to 12 UI units and changed the pulse from 45–100% to 85–100% opacity. The highlight no longer multiplies its opacity by the translucent HUD graphic alpha. Width, minimum alpha and pulse duration are exposed on TutorialPresenter. Previous outline settings, including useGraphicAlpha, are restored when the instruction releases ownership. The existing 196-check tutorial runtime verification passed in the disposable project.

### Single-frame highlight correction

The expanded uGUI Outline duplicated the entire colored card in four offset directions, producing overlapping borders. It has been removed from both information targets. TutorialGuidance now contains one reusable hollow, sliced Image using Unity's existing neutral UI sprite. It follows the target bounds with padding, stays white, cannot intercept input, and hides when the instruction releases ownership. No new artwork or shader was generated. A rendered 800×1600 game-view image was inspected at `/tmp/FloodTutorialCleanHighlight.png`; it shows one clean white frame outside the unchanged Moves card. Eight focused checks and the 196-check tutorial regression passed in the disposable project.

### Level 1 double-tap reset lesson

Added the persisted semantic step `reset-view` immediately after zoom and before independent play. It asks the player to double-tap anywhere (double-click on desktop) to reset the board's pan position and zoom using the existing camera reset animation. The lesson recognizes taps over non-navigational HUD UI as well as the board; ordinary UI gesture restrictions remain unchanged outside this step. A single tap or a programmatic reset cannot complete it. Completion is checkpointed only after the user-triggered reset finishes. Orientation is retained, matching the existing camera behavior. The 203-check tutorial verification passed in a disposable project, including saved-step validation, single-tap rejection, automatic-reset rejection, actual pan/zoom restoration, animation completion and unchanged move count.

### Tutorial currency and victory reward labels

Removed the legacy fixed +100 coins / +5 diamonds labels from VictoryPopup. Each eligible outcome records its payout in the existing economy audit history, atomically with the wallet transaction. The popup reads this attempt receipt and refreshes on economy changes; displaying or refreshing it cannot award currency again. Amounts include credits deferred by wallet caps. Non-improving replays and practice runs show +0. Existing reward rates and eligibility rules are unchanged. Tools → Flood Fill → Tutorial → Play Tutorial continues to use a disposable profile, so its balances do not alter the player's real wallet.

The updated tutorial verification passed **228 checks** in `/tmp/FloodLevelVerify`, including actual payouts for all six lessons, popup labels, live currency refresh, receipt reload, duplicate-payment prevention, zero-reward replay/practice and final Main Menu wallet labels. The separate older economy regression did not pass: it stops on obsolete authored UI-count/card assumptions before its transaction checks. No real player data was reset or changed by verification.

### Level 1 time and score explanations

Added two acknowledged HUD explanations between Moves and Coverage: Time Elapsed, then Score. They use the existing white information frame with no hand pointer. The score explanation describes region-merge points, additional merge bonuses, the victory bonus and difficulty/move-efficiency scaling. Both semantic steps are accepted in saved checkpoints. Existing checkpoints at other steps remain valid. The updated full tutorial verification passed **248 checks** in the disposable project, including the new step order, HUD targets, checkpoint validity, unchanged moves/score during explanations and the six teaching routes.

### Continue from onboarding into Level 7

Removed the final onboarding result override to Main Menu. Its primary action remains Next Level and commits onboarding completion before starting ordinary numbered Level 7. Practice retains Back and returns to How to Play. Cold recovery of an already completed final checkpoint retains the normal menu route. The full disposable-profile tutorial verification passed **250 checks**, including the actual authored result action, Level 7 launch with no tutorial state/restrictions, durable completion and existing replay/practice/Continue behavior.

### All four final tutorial result controls

Onboarding is now committed as complete as soon as the final victory result is ready, before the player chooses a button. This releases the tutorial navigation gates so Home and Levels appear alongside Next Level and Replay. Subsequent actions use the standard result handlers; Replay is an ordinary Level 6 replay. Practice tutorials retain their existing behavior. Verification passed **255 checks** in the disposable project, including visibility/interactability of all four authored controls, completion before navigation and the actual Next Level transition to Level 7.

### Direct tutorial text editing

Tutorial Menu now opens with Tutorial Level and Step dropdowns, the current instruction text and Save Text. All teaching steps are listed automatically, including dynamic color-specific instructions and each lesson introduction. Saving stores a per-lesson text override with Unity Undo support; no IDs need to be entered. Raw configuration remains available under Advanced Configuration. Default instructions are shared by runtime and the editor so the editor displays the actual default wording. The disposable Unity project compiled and the full tutorial verification passed **255 checks**.

### Restore guidance after closing and reopening during onboarding

The saved tutorial state was restored correctly, but Route rendered its instruction before asynchronous Continue loading had finished. Loading hid that panel while the displayed-step cache still treated it as visible. Route now defers presentation to the normal ready/HUD path; loading invalidates the presentation cache, and Refresh recreates guidance whenever its panel is hidden even if the semantic step is unchanged. Saved board state, step IDs and completion rules are preserved.

The old code was reproduced failing after the resumed HUD had remained ready for multiple frames. The fixed full tutorial suite passed **255 checks**. Separate Unity process starts passed **25 checks** for the Time Elapsed step and **22 checks** for double-tap reset, including visible matching instructions, reading/highlight controls, repeated reloads, action-driven advancement, preserved board/moves and unfinished onboarding remaining incomplete. Backup recovery and idle guidance also passed **12 checks**. Verification used disposable profiles only; existing player data was not reset.

### Anchor power-up introductions to their buttons

The introductory prompts in lessons 2–5 now target Color Swap, Smart Hint, Color Blast and Undo respectively. The existing hollow white information frame highlights the introduced button, and the prompt follows its upper edge with a 24-unit gap while remaining inside the guidance frame. Other tutorial prompts retain their existing placement, including the independent Auto Solver explanation near the top HUD. No artwork was generated. The full disposable-profile tutorial verification passed **267 checks**, including visible introduction targets, prompt/button bounds and white-highlight visibility for all four power-ups.

### Dismiss the final independent-play prompt

During the independent step, mouse/touch presses anywhere in the gameplay HUD and ordinary color/button/gesture activity now hide the prompt. Dismissal is saved on TutorialState independently of lesson completion; the next lesson or a restarted lesson gets a fresh prompt. Refresh and Continue respect that flag, while required teaching steps retain their existing acknowledgement/action requirements. The pointer that completes the preceding step cannot immediately dismiss a newly displayed prompt in the same frame. Optional later inactivity guidance remains available and can also be dismissed by activity.

The full disposable-profile verification passed **286 checks**, exercising generic input activity and real color-selection callbacks across all six lessons, saved dismissal, no move consumption, no prompt resurrection on Refresh and complete tutorial progression. Physical touchscreen input was not exercised in batch mode.

### One starter Auto Solver after onboarding

Completing the solver lesson now grants one genuine player Auto Solver together with the durable onboarding-completed flag in a single inventory transaction. The grant has its own tutorial receipt flag and audit entry; it does not increment developer stock. Cold final-result recovery uses the same completion path. Practice, ordinary replays, previously completed/migrated profiles and repeated completion checks grant nothing further. Consuming the starter solver does not refill it. Initial pre-tutorial solver stock remains zero, and later acquisition continues through the existing achievement/rewarded-ad paths. The default solver explanation mentions the starter grant while retaining the current rewarded-ad availability description.

The full disposable-profile tutorial verification passed **292 checks**, including the single grant, reload durability, real player provenance, no duplicate grant, practice isolation and no automatic refill after consumption.

### Single-scene Play Tutorial when starting from splash

The Editor command previously added FloodFill3DDemo to the open splash scene. Entering Play then ran both scenes and allowed the splash to queue another main-scene load. Play Tutorial now temporarily selects the main scene as EditorSceneManager.playModeStartScene instead of opening it additively. Stopping restores the prior start-scene override and Unity restores the untouched Editor scene setup. Existing disposable-profile isolation remains in place, including repeated tutorial restarts. Cleanup retains support for an older run that had already added a scene.

Disposable Unity regressions passed for invoking the command after a normal splash handoff, while the splash video has a gated main-scene preload, and directly from the main scene. Each path checks exactly one main scene/gameplay manager, repeated invocation, restored Editor start/scene selection and byte-identical original inventory/wallet/onboarding, campaign catalog and Continue data. The early-splash fixture is warmed into a healthy installed profile before capturing the preservation baseline, so normal first-load economy reconciliation is not mistaken for tutorial-tool writes. No production player data or scenes were reset.


### Mobile tutorial power-up sizing

The previous forced rebuild could run before the mobile HUD had a usable width. Disabling the layout group afterward froze collapsed button dimensions. PowerUpBar now leaves layout responsive, hiding unintroduced slots with CanvasGroup alpha and interaction controls instead of removing their GameObjects from layout. Authored prefab dimensions, placement, text colors and font sizes were not changed.

The full tutorial verification passed **334 checks**, including enabling the bar at zero row width, resolving and resizing the row to multiple widths, usable button and label bounds, hidden-slot input blocking and restored normal controls. A **1080×2400 Editor render** confirmed normal button proportions and horizontal labels. Android and iOS production scripts both compiled successfully (65 assemblies each). This verifies script compilation and Editor rendering; a rebuilt app still needs physical-device review.


### Achievement tracking begins after onboarding (6 December 2026)

Onboarding and practice now create no achievement attempts. The shared tracking policy also rejects recovered tutorial attempts, including older saves that marked them eligible. Historical initialization and development reconciliation exclude the six teaching clears; completing onboarding cannot backfill their achievement progress. Ordinary play starts tracking immediately afterward, retaining existing developer-testing and player-solver eligibility rules. Existing earned achievements are preserved. Tutorial level rewards, campaign progression and the single starter solver are unchanged.

The disposable Unity live regression passed **396 checks** with no script compilation errors. It played all six lessons with zero achievement values, checked a committed tutorial resume and legacy eligible-checkpoint recovery, rejected historical tutorial backfill after completion, and completed ordinary Level 7 through normal moves to unlock First Steps. Practice isolation, ordinary Continue, tutorial payouts and starter stock also passed.


### Durable notification delivery on menu and victory screens

Notifications now wait for the main menu or a settled victory screen. Navigation immediately hides an interrupted banner without acknowledging it, so the next eligible screen can present it again. Achievement tiers use their existing persisted completed/seen state, including bounded-queue overflow; progression unlocks keep their original notice IDs until acknowledged. Generic content messages are saved in a profile-scoped pending list. Notifications are also deferred while the splash handoff holds time at zero. Reward inspection no longer marks unshown banners as seen.

The isolated Unity regression passed **21 checks**: gameplay and preview suppression, startup-cover deferral, victory delivery, navigation interruption, recreated presenter recovery, generic-message persistence, overflow refill, acknowledgement and disk reload. The test uses an empty scene with the authored notification prefab and disposable player data. Production scripts compiled successfully.


### Color Merge curriculum, 8 December 2026

Curriculum version 3 replaces Color Swap with whole-object Color Merge. The current sequence is Basics → Color Blast → Smart Hint → Color Merge → Undo → Auto Solver. Levels 1, 3, 5 and 6 retain their original serialized teaching data. The power-up bar now places Blast, Hint and Merge from left to right. Compatible old lessons resume their boards; unfinished old curricula receive missing teaching through durable catch-up routing. Completed onboarding is not repeated. Merge's free mandatory demonstration consumes its once-per-attempt limit but no permanent stock.

The implementation and migration details, complete modified-file list and validation limits are recorded in `ColorMergeImplementationReport.txt`; individual test results are in `ColorMergeVerificationResults.txt`. The full six-lesson regression passed 389 checks with the revised flow and retained practice/Continue isolation.
