# Flood Fill 3D — Pre-Tutorial Implementation Audit

**Inspection date:** 3 December 2026, Asia/Karachi  
**Source snapshot:** Git `0519010`, inspected after the script renames and Data-menu changes.  
**Scope:** Inspection and documentation only. No tutorial was implemented. No gameplay scripts, prefabs, scenes, configuration assets, project settings, or player saves were changed. No Unity session, build, device test, reset command, or gameplay test was run for this audit.

## Reading this report

- **Confirmed** means supported by the current C# source or serialized project assets. It is not a claim that the behavior was exercised during this audit.
- **Runtime verification required** marks behavior that needs execution, device observation, or a particular player's existing saved definitions.
- **Proposed extension** identifies future integration work, not functionality already present.
- Script names below use the **current names**: `GameManager`, `MobileUI`, `PowerUpController`, `EconomyService`, etc. The `Assets/FloodFill/Scripts/ThreeD` folder, `FloodFill.ThreeD` namespaces, legacy resource names, save keys, prefab names, and some GameObject names remain intentionally unchanged.
- Source locations use `path:line`. Line numbers refer to this snapshot; methods and classes are included so findings remain locatable after edits.

### Important findings before tutorial design

1. The application currently opens the Main Menu. There is no implemented onboarding router or reliable dedicated first-launch/tutorial flag.
2. Full Grid is an **outer shell**, not a solid volume. Fresh Full Grid/Easy levels 1–6 are all **4×4×4 with 56 occupied cubes**, using six palette colors and seeded color generation.
3. Normal moves can recolor **any** selected connected same-color region. The player is not restricted to growing one permanent starting territory.
4. The HUD fill measures cumulative **coverage**, while victory requires the **current connected component** to contain the entire board. These are different quantities.
5. Smart Hint calculation is reusable independently of payment. The normal controller display path charges inventory and records assistance/usage. Its free development-preview path can mark an attempt achievement-ineligible; it is not a neutral tutorial API.
6. Undo is a **single previous-action snapshot**, not a stack. It restores board/scoring/goal state and moves, but does not rewind elapsed time or refund previously consumed power-ups.
7. Player Auto Solver and testing solvers have deliberately different policies. Development Tools/Editor solves simulate ordinary performance progression; the player consumable imposes restricted completion. A tutorial must not accidentally use either policy as its allowance mechanism.
8. Save infrastructure already covers most gameplay state, but no tutorial progress, active targeting/hint presentation, or animation timeline is persisted.
9. Advertisements are placeholders. Current source does not implement rewarded-ad acquisition, including the proposed two-ads-for-one-solver acquisition flow.
10. The victory popup still displays fixed `+100` and `+5` labels. Actual monetary rewards come from `EconomyRules`, not those display labels.

---

## 1. Current project architecture

### 1.1 Engine, platforms, scene, dependencies

| Item | Current evidence |
|---|---|
| Unity | `6000.5.8f1`, revision `5cb7df797b7d`; `ProjectSettings/ProjectVersion.txt:1`. |
| Build entry/startup scene | The only enabled scene in `ProjectSettings/EditorBuildSettings.asset:7` is `Assets/FloodFill/Scenes/FloodFill3DDemo.unity`. There is no separate Main Menu scene in the build list. |
| Platforms | An Android build profile exists at `Assets/Settings/Build Profiles/Android™.asset`. Android minimum SDK is 26, target SDK is automatic, and architecture value 2 selects ARM64. iOS minimum version is 15.0. Mobile input/runtime handling supports Android/iOS; mouse/Editor handling also exists. An authored iOS build profile or signed device build was not verified. |
| Application identity | `DefaultCompany` / `Flood Fill`, version `1.0`, in `ProjectSettings/ProjectSettings.asset:15`. These names affect normal Unity save/preference locations. |
| Input | `activeInputHandler: 1`: new Input System. Source also has legacy input branches. `Packages/manifest.json` lists Input System `1.20.0`. |
| UI/rendering | uGUI `2.5.0`, TextMesh Pro UI, URP `17.6.0`, FlatKit materials/shaders, DOTween, NaughtyAttributes. Test Framework `1.7.0` is installed. |
| Other packages | Purchasing `5.4.2` is installed, but package presence does not establish a live shop/IAP or rewarded-ad integration. Several Unity 2D packages remain infrastructure; the standalone 2D gameplay version is gone. |

The scene has GameObjects still named `GameManager3D`, `VoxelBoardManager3D`, `CameraRig`, `Directional Light`, and `EventSystem`, plus nested prefab instances such as `FloodFillCanvas` and the audio prefab. Old names on those GameObjects are not old script classes.

### 1.2 Main responsibilities and dependencies

| System | Current source and role |
|---|---|
| Gameplay coordinator | `Assets/FloodFill/Scripts/ThreeD/Gameplay/GameManager.cs:148`, `GameManager.Start`, numbered/custom/legacy campaign launch, load orchestration, move acceptance, outcome scheduling, timer and checkpoints. Its partial files integrate goals, power-ups, Undo, scoring, achievements and economy. |
| Logical/visual board | `Assets/FloodFill/Scripts/ThreeD/Board/VoxelBoardManager.cs:173`, generation, restoration, voxel picking, same-color component recoloring, capture/coverage, pooled voxel objects, reveal/victory effects. `VoxelCell.cs` holds logical color and visual tweens. |
| Camera | `Assets/FloodFill/Scripts/ThreeD/Camera/OrbitCameraController.cs:109`, bounds framing, orbit/pan/zoom, save/restore. `PowerUps/OrbitCameraController.Hints.cs` adds hint visibility/focus. |
| Navigation/HUD | `Assets/FloodFill/Scripts/ThreeD/UI/Mobile/MobileUI.cs:87`, `BuildUI`, authored screens and navigation. `MobileUIBootstrap.cs:9` locates and initializes the authored Canvas; it does not construct an alternative gameplay scene. |
| Input/feedback | Board pointer handling, `Camera/OrbitCameraController.cs`, `Input/TouchInput.cs`, `UI/UIActionBinding.cs`, `UI/ColorButton.cs`, uGUI and the Input System. |
| Progression | `Assets/FloodFill/Scripts/ThreeD/Progression/LevelProgression.cs:13`, a 1,200-slot preference catalog, unlocks, stars/goals, best records, notices and monetary provenance. `LevelRules.cs` defines schedules and access rules. |
| Solver | `Assets/FloodFill/Scripts/ThreeD/Solver/MoveSolver.cs:10`, `RegionGraph`, `Solver`, `MoveSimulator`, `SolverValidator`, `MoveBudgetCalculator`. The same engine supports generation analysis and assistance. |
| Goals | `Assets/FloodFill/Scripts/ThreeD/Goals/GameManager.Goals.cs:31`, definition publication/restoration; `SecondaryGoalGenerator`, `SecondaryGoalTracker`, `SecondaryGoalsUI`. |
| Power-ups | `Assets/FloodFill/Scripts/ThreeD/PowerUps/PowerUpController.cs:101`, targeting and hints; `GameManager.PowerUps.cs` commits edits; `GameManager.Undo.cs` commits/restores Undo. |
| Inventory/economy | `PowerUps/PowerUpInventory.cs:8` owns the durable inventory/economy store and pending checkpoint journal. `Economy/Runtime/EconomyService.cs:11` coordinates wallet, purchases, reward ledger and solver activations; `Economy/Core/EconomyRules.cs` applies transaction rules. |
| Achievements | `Achievements/Runtime/AchievementService.cs:13`, persistent service and durable receipt recovery; `Achievements/Core/AchievementEngine.cs` applies action/outcome/catalog metrics. |
| Persistence | `Persistence/SessionPersistence.cs:113` saves current gameplay; `Goals/NumberedLevelPersistence.cs:51` saves immutable numbered definitions; `Persistence/ProfilePaths.cs` separates real and isolated Editor profiles. |
| Presentation | `UI/Results/VictoryPopup.cs`, achievement notifications, economy popups, `UIState`, safe-area fitting, audio signals and `AudioManager`. |

**Dependency chain for a move:** palette/picking → `GameManager` validation → board logical edit → scoring/goals/achievement probes → checkpoint/inventory/economy recovery → HUD/outcome presentation. Tutorials should reuse that chain rather than mutate voxel colors and counters independently.

### 1.3 Configuration assets

All of these exist and were inspected as serialized assets:

- `Assets/FloodFill/Resources/FloodLevelRules.asset` → `LevelRules`: 100 levels/category, 15-level size bands, difficulty/custom gates.
- `Assets/FloodFill/Resources/FloodGameBalance.asset` → `GameBalance`: scoring version 2, allowance extras, complexity, star thresholds and score formula.
- `Assets/FloodFill/Resources/FloodPowerUps.asset` → `PowerUpSettings`: enabled powers, move costs, hint search/presentation, visuals and usage tracking.
- `Assets/FloodFill/Resources/FloodSecondaryGoals.asset` → `SecondaryGoalSettings`: difficulty tuning, weighted goal pools and bounded generation.
- `Assets/FloodFill/Resources/FloodEconomy.asset` → `EconomyConfig`: balances, stock, prices, reward templates, limits and **future** advertisement settings.
- `Assets/FloodFill/Resources/FloodEconomyVisuals.asset` → `EconomyVisuals`: currency/power icons, popup artwork and font.
- `Assets/FloodFill/Resources/FloodAchievements.asset` → `AchievementSettings`: feature flags, database, UI assets, notification and persistence settings.
- `Assets/FloodFill/Achievements/FloodAchievementDatabase.asset` → `AchievementDatabase`, referencing `AchievementDefinitionAsset` files under `Achievements/Definitions`.
- `Assets/FloodFill/Resources/FloodUISkin.asset` → `UISkin`, plus authored `UIState` components that own per-control sprite states/sizes.
- `Assets/FloodFill/Scripts/ThreeD/Audio/AudioSettings.cs` defines audio configuration types; the authored audio prefab/mixer supply the live audio setup.

Runtime scripts can use resource fallbacks when serialized references are absent. For example the scene's `secondaryGoalSettings` reference is null, so `GameManager.Goals.cs:13–21` loads `FloodSecondaryGoals`.

### 1.4 Persistence across scenes and normal session flow

`AchievementService.Awake` (`AchievementService.cs:45`) and `AudioManager.Awake` (`Audio/AudioManager.cs:122`) use `DontDestroyOnLoad`. Inventory, progression, solver gates, caches and economy also have static process state, but are not separate persistent scene managers. Board, gameplay manager and Canvas belong to the gameplay scene. Normal screen changes activate panels; they do not call scene loading.

Normal flow:

1. Load the one authored scene; initialize UI/services, profile and cached Continue state.
2. Display Main Menu. Play opens Levels; Custom opens its gated setup panel; Continue restores unfinished gameplay.
3. `MobileUI.StartSelectedLevel(mode,difficulty,level)` calls `GameManager.StartNumberedLevel`; load/reuse the definition or generate/analyze/publish it.
4. Reveal the board, play its start animation, start timing, and allow moves.
5. Accept moves and power-up transactions through existing manager methods.
6. On win/loss, freeze relevant input, finalize records, save terminal state, play effects, then reveal result UI.
7. Next Level, Replay, Levels and Home navigate through the same manager/UI, preserving appropriate records and unfinished Continue state.

The old `StartCampaignGame` code remains a separate **legacy sequential campaign** path. The current Play menu uses numbered Levels, not that legacy mode.

---

## 2. Application startup and first-launch detection

### 2.1 Current startup ordering

`MobileUI.Awake → BuildUI` (`UI/Mobile/MobileUI.cs:77–113`) sets up solver inventory, saved-level recovery UI, economy, achievements, authored controls and development tools; loads custom selection preferences; subscribes to manager events; then calls `Show(menu)`. `MobileUI.Start` retries initialization and refreshes Continue.

`MobileUIBootstrap.AttachToExistingDemoScene` (`MobileUIBootstrap.cs:9–26`, `AfterSceneLoad`) finds the manager/Canvas and initializes the existing UI if needed. A missing authored Canvas is an error, not a reason to build new screens at runtime.

`GameManager.Start` (`Gameplay/GameManager.cs:148–177`) validates references, subscribes to picking/start animation, loads legacy campaign preferences, calls `TryRestoreSavedSession`, hides any restored board and disables its input, then emits `UIChanged` and `ManagerReady`. These UI and manager initialization paths interleave through Unity lifecycle ordering; a new router must explicitly synchronize them.

`MobileUI.InitializeEconomyUI` (`Economy/Runtime/MobileUI.Economy.cs:15–22`) ensures economy, reconciles progression rewards, initializes `EconomyUI`, and recovers any interrupted paid solver activation. `PowerUpController.Awake` also configures inventory (`PowerUpController.cs:47–52`). `AchievementService.Awake` loads its persistence, imports recoverable historical progress, reconciles reward claims and writes a missing profile header.

**Implication:** initialization itself can create an economy store, achievement header and preference catalog before a menu decision. Testing `economy.initialized` only after initialization does not prove that a player existed before this launch.

### 2.2 First launch, existing profiles, Continue

There is no tutorial/first-launch flag or tutorial state in current runtime scripts or session schema. Existing profile evidence is distributed among:

- Preference catalog `FloodFill3D.LevelCatalog.v1`, legacy campaign progress, setup/audio preferences and legacy solver-stock key.
- `power-up-inventory-v1.json` and its recovery backup: initialization, profile ID, balances, revisions, claims, stock and pending transactions.
- `flood-fill-achievements-v1.json` and backup: profile/tracking metadata, completion records, receipts and statistics.
- `flood-fill-3d-session-v1.json`: unfinished or terminal session.
- `numbered-levels-v1/*.json`: previously generated immutable definitions.

`GameManager.RefreshContinueAvailability` (`GameManager.cs:298–307`) first recovers pending inventory-session writes, then uses a file-stamp cache or loads and validates the session. Validation requires an unfinished valid board, supported dimensions/mode, finite timer, valid counters and **moves remaining**; terminal wins/losses are not Continue candidates (`IsResumableSession`, lines 1188–1211).

`MobileUI.RefreshContinue` (`MobileUI.cs:597–616`) activates and enables Continue only when available. `Continue` (`586–596`) calls `ContinueSavedGame`, enters HUD/loading on success, or returns to Main Menu and refreshes availability on failure. The board may be reconstructed hidden at startup; **the player is not automatically redirected into that unfinished game**.

### 2.3 Direct launch and safest future route

Programmatic numbered launch exists:

- `GameManager.StartNumberedLevel(int mode,int difficultyIndex,int level)` (`GameManager.cs:181`) validates progression locks and starts loading.
- `MobileUI.StartSelectedLevel(int mode,int difficulty,int level)` (`MobileUI.cs:579`) also sets UI `started` and navigates correctly.

There is no implemented startup parameter/deep link/tutorial redirect that calls these automatically. Calling the manager alone would omit UI `started`/screen coordination; calling it during `MobileUI.Awake` before `GameManager.Start` risks competing with startup restoration.

**Proposed extension:** place an initialization/routing decision around the existing initial `Show(menu)` and `ManagerReady` boundary. Wait for a built UI, ready manager and initialized/reconciled profile services; then choose normal menu, tutorial launch, or tutorial resume. Capture pre-existing-profile evidence before initialization writes, or perform an explicit profile migration that records that provenance.

For existing players, evaluate multiple pieces of durable evidence rather than a newly missing tutorial flag. A profile with completion/receipt/history or a valid unfinished session should not be treated as brand-new simply because a future tutorial flag is absent. Preserve corrupt/unsupported existing data and route to recovery instead of treating damage as a fresh install. A previous install with no gameplay and a brand-new empty profile can be ambiguous; handling that migration is a product policy, not something the current source resolves.

---

## 3. Numbered level progression

### 3.1 Identities, gates and size schedule

`LevelRules.cs:42–51` and `LevelProgression.cs:48–67,112–129` define:

| Player-facing mode ID | Meaning | Board enum / custom index |
|---|---|---|
| 0 | Full Grid | `VoxelVolumeMode.HollowCube = 0`; custom/manager option index 1. |
| 1 | Random Shape | `VoxelVolumeMode.Procedural = 2`; custom/manager option index 0. |
| 2 | Items | `VoxelVolumeMode.Items = 3`; custom option index 2. Generation support exists, but numbered Items selection/start/page changes are blocked by the current Coming Soon UI. |

Do not interchange numbered mode IDs, custom indices and the non-contiguous board enum values.

Difficulties are UI **Easy, Medium, Hard, Expert**, while the enum is `Difficulty.Easy, Normal, Hard, Perfect` (`Solver/SolverModels.cs:6`). Each category reserves 100 levels: **3×4×100 = 1,200** records, including Items. The current configuration uses all 100.

- Easy is initially unlocked in each numbered mode's data.
- Medium requires 25 Easy completions **in the same mode**.
- Hard requires 25 Medium completions in that mode.
- Expert requires 25 Hard completions in that mode.
- Within a difficulty, level N requires N−1 completed; already completed levels remain replayable. Rules can retain historical unlocks/completed categories after configuration changes.
- Custom unlocks after 15 Medium completions; eligible custom modes are Full Grid/Random Shape, with independent mode access enabled. Custom difficulty follows numbered difficulty access, with the configured allowance for Easy/Medium. Items is not an eligible custom mode.

Configured size advances every 15 levels and clamps at the last size:

| Difficulty | Levels 1–15 | 16–30 | 31–45 | 46–60 | 61–75 | 76–90 | 91–100 |
|---|---:|---:|---:|---:|---:|---:|---:|
| Easy | 4 | 6 | 8 | 10 | 12 | 12 | 12 |
| Medium | 6 | 8 | 10 | 12 | 15 | 15 | 15 |
| Hard | 8 | 10 | 12 | 15 | 18 | 18 | 18 |
| Expert | 8 | 10 | 12 | 15 | 18 | 20 | 20 |

Source: `Assets/FloodFill/Resources/FloodLevelRules.asset`; `LevelRules.BoardSize` at `LevelRules.cs:42`.

Identity is `(mode,difficulty,level)`, serialized as `"mode_difficulty_level"`; catalog index is `(mode*4+difficulty)*100+level-1`. Seed is `unchecked(0x46463344 + index*104729)` (`LevelProgression.cs:112–129`). The seed is deterministic; it is not the full saved layout.

### 3.2 Definition generation and reuse

`GameManager.RestartGame/LoadLevel` (`GameManager.cs:422–503`) attempts to load an existing numbered definition first. Otherwise it sets the numbered seed, generates the board, solves it off-thread, validates a winning solution, derives allowances/goals and publishes a definition.

`NumberedLevelDefinition` (`Goals/SecondaryGoalModels.cs:42`) contains identity, versions, seed, palette, compact initial board, board hash, stored budget profile, witness region/color sequence, region counts, goals and generation parameters. `SessionPersistence.SaveLevel` (`Goals/NumberedLevelPersistence.cs:69–78`) hashes/packs it and refuses to replace an existing file. Definitions live in `ProfilePaths.PersistentPath/numbered-levels-v1/{id}.json`.

`TryLoadLevel` (`NumberedLevelPersistence.cs:51–67`) checks version/identity/hash, reconstructs the graph, checks the winning trace within the stored allowance, and checks every assigned goal against that trace. A damaged definition is preserved and reported; replacement requires the explicit restart/overwrite confirmation path.

**Important nuance:** the definition file is immutable, but replay restoration recalculates the live allowance using the stored reference solution/region count and the **current balance snapshot** (`GameManager.Goals.cs:55`). An ongoing session instead carries its own allowance/scoring snapshot. Do not assume changing balance assets leaves future replays' move budgets unchanged.

### 3.3 Full Grid / Easy / levels 1–6

These facts are determinable from current source and assets for **new definitions generated under the current schedule**:

| Level | Numbered identity | Bounding dimensions | Occupied cubes | Palette entries | Seed |
|---|---|---|---:|---:|---:|
| 1 | `0_0_1` | 4×4×4 | 56 | 6 | 1179005764 |
| 2 | `0_0_2` | 4×4×4 | 56 | 6 | 1179110493 |
| 3 | `0_0_3` | 4×4×4 | 56 | 6 | 1179215222 |
| 4 | `0_0_4` | 4×4×4 | 56 | 6 | 1179319951 |
| 5 | `0_0_5` | 4×4×4 | 56 | 6 | 1179424680 |
| 6 | `0_0_6` | 4×4×4 | 56 | 6 | 1179529409 |

Full Grid uses `CreateHollowCubeMask`, not 64 solid voxels: `4³−2³=56`. See `Board/VoxelBoardManager.cs:1043–1071`. The scene palette has six entries (green, purple, yellow, orange, blue, cyan); six available colors does not prove that every generated board uses every color.

For **each** of these levels:

- Geometry is the shell; initial color indices use a seeded `System.Random`, with the numbered seed XOR `0x5F3759DF` (`VoxelBoardManager.cs:212`). The selected generated definition is then stored and reused.
- The layout is therefore **generated deterministically and persisted**, not an authored tutorial board. Old per-player definitions can retain older dimensions/layouts; the table is not a claim about those files.
- Let `S` be the validated reference solution length and `R` initial region count. `R≤56`, so current complexity multiplier is 1. Easy allowance follows the ordered allowance formula in section 4, starting from `S + max(6, round(0.5*S))`; ordering against Medium/Hard/Expert is also applied.
- The exact numeric `S`, allowance, starting component, arrangement and goal targets were **not generated or measured during this audit**. Those require a saved definition or a controlled runtime generation run. Seeds alone are not an observed solution.
- A new playable numbered definition is accepted only with a validated within-budget winning witness (`GameManager.Goals.cs:31–44`). That establishes a demonstrated solution, not proof of optimality and not solvability after arbitrary bad player moves.
- Up to three optional goals are generated from a validated trace. The serialized Full Grid/Easy pool enables Move Saver, Final Color, Big Capture, Quick Start and Speed Run; the actual subset/targets depend on the trace and bounded candidate generation. Goal generation can return fewer goals, and an exception is handled by an empty goal array. There is no fixed per-level authored goal list in the project.
- The ID/file can represent an individual customized definition, but there is **no per-level designer override asset or tutorial authoring selector** currently installed. Existing files cannot simply be overwritten by `SaveLevel`; customization must respect hash/witness validation, versioning and existing-player migration.

### 3.4 Completion, Next Level and tutorial suitability

`GameManager.ScheduleResult` (`GameManager.cs:1112`) records completion/stars/goals according to assistance policy, advances legacy campaign where applicable, checkpoints and reveals results after effects. `MobileUI.PlayAgain`/result action (`MobileUI.cs:654–669`) starts N+1 within the same category, opens Levels at the final numbered level, continues legacy campaign, or restarts custom gameplay. Replay restarts the same identity, loads the saved initial definition and creates a new attempt; best records and reward deduplication remain separate.

**Feasibility, without choosing a design:** using ordinary first-six IDs would reuse unlocks, definition files, checkpoints, progression and UI directly, but existing players may already own different immutable definitions; tutorial actions can also grant real rewards and clash with goals. Separate controlled tutorial definitions would isolate pedagogy/versioning and migration, but need an explicit launch/identity/eligibility extension to the existing loader/save model. Both can reuse the same board and move engine. No option is selected or implemented by this audit.

---

## 4. Current gameplay mechanics

### 4.1 Accepted move semantics

`GameManager.SelectColor` (`Gameplay/GameManager.cs:370`) validates availability/index and ignores reselecting the already selected paint color. Accepted changes update `SelectedColorIndex`, count goal color selections, emit audio feedback, refresh UI and queue a selection-only save.

`HandleVoxelClicked` (`GameManager.cs:388`) first gives active power-up targeting the click. A normal move requires an interactable game and a selected paint color. `VoxelBoardManager.RecolorConnectedRegion` (`Board/VoxelBoardManager.cs:559–626`) rejects null/foreign cells, invalid colors and a target already equal to the selected color. Otherwise it breadth-first visits the clicked cube's face-connected original-color component, changes its logical colors immediately, then recalculates the newly selected connected component and merges the scoring-region union table.

- Six-axis face adjacency is used; diagonal touching does not merge regions.
- Any selectable region can be clicked, including one outside the previously captured component.
- The new component becomes the active captured component. Old captured flags are cleared before membership is rebuilt (`RecalculateCapturedRegion`, lines 1301–1366).
- A valid different-color recolor costs **one move**, even if it creates no useful merge. The code does not reject a move merely for zero region reduction.
- `LastNewlyCapturedCount` compares the new active membership against the previous active membership. It is not always the number of first-ever covered cubes.
- Invalid/no-color/same-color normal selections do not consume a move. There is no dedicated invalid-move event at those early returns.
- Selecting paint alone costs no move. Goal rules can count changes of selection separately from executed moves.

**Concrete example:** in a face-connected line with colors `[green, green, blue, yellow]`, choose blue and click either green cube. Both connected green cubes become blue; the adjacent blue merges, producing `[blue, blue, blue, yellow]`. The active component changes from the old membership to those three cubes, move count increases by one and region count falls from 3 to 2. Clicking a blue cube with blue selected is rejected. Choosing purple and recoloring that three-cube blue component to purple is accepted but need not merge any other region. The same operations apply to an exposed line/patch on a 3D shell.

### 4.2 Progress, terminal conditions, timing and animation

`GameManager.CapturedPercentage` returns **`CoveredPercentage`** (`GameManager.cs:137`): the union of cubes covered during the attempt. `VoxelBoardManager.CapturedPercentage` instead measures the current component, and `IsFullyCaptured` requires current captured count equal to total (`VoxelBoardManager.cs:143–158`). `MobileUI.Refresh` fills the HUD bar using manager coverage (`MobileUI.cs:693`). Consequently a high or even full cumulative bar is not independently a win proof. Tutorial wording must distinguish coverage from making the whole board one connected color/component.

After a normal move, the manager checks **win before move exhaustion** (`GameManager.cs:408–418`): a winning last allowed move wins; otherwise `MoveCount >= CurrentMoveBudget` loses. New levels without a validated solution fail preparation rather than starting with an arbitrary fallback allowance (`ApplyEmergencyMoveBudget`, line 1003).

The timer uses unscaled delta time but requires focus (or batch mode), an active nonsuspended elapsed timer, playable/executing-power state and positive `Time.timeScale` (`GameManager.cs:110–116`). Pause/economy modal holds, loading and application suspension stop appropriate accumulation. Ordinary color-wave cosmetics do not impose a blanket normal-move input lock. UI time is formatted as `MM:SS` or `HH:MM:SS` and refreshed in `MobileUI.LateUpdate` (`MobileUI.cs:436`). Reading a non-pausing goals/tutorial overlay can still use game time.

`VoxelCell.AnimateColor` immediately updates `ColorIndex` before visual tweening (`Board/VoxelCell.cs:151`). Normal moves may be accepted while earlier normal color visuals finish; power-up readiness and solver playback explicitly use `VisualsSettledAt`. Start reveal, Undo, pause, loading, direct power execution and player solver input restrictions have separate gates. `ScheduleResult` saves the terminal state, starts victory/last-move effects and waits `animationDuration + resultRevealDelay` before result UI (`GameManager.cs:1143–1159`). A tutorial must not treat the first terminal `UIChanged` as proof that result animation has completed.

### 4.3 Allowance, score and stars

Authoritative current formulas are in `Solver/GameBalanceValues.cs:55–100`, `Solver/MoveBudgetCalculator.cs:8–18`, `Gameplay/GameManager.Balance.cs:12–73` and `Resources/FloodGameBalance.asset`.

For a validated reference length `S` and initial region count `R`:

1. Complexity `K` is 1 below 80 regions, 1.1 from 80, 1.25 from 150, 1.4 from 250, 1.6 from 400.
2. Base extras by difficulty are `max(minimum, round(S*percentage))`: Easy `(6,50%)`, Medium `(4,30%)`, Hard `(4,15%)`, Expert `(3,5%)`.
3. Adjusted extras are `round(baseExtra*K)`.
4. Start with `S+adjustedExtra`, processing Expert back to Easy. Each easier allowance is at least the next harder allowance +1. Rounding uses midpoint-away-from-zero. These are reference-based allowances, not mathematically minimum-move guarantees.

Scoring version 2:

- Let `Q = min(max(0, regionsBefore−regionsAfter), max(0, lowestPreviouslyReachedRegionCount−regionsAfter))` with farming prevention enabled.
- Move points are `10*Q + 5*max(0,Q−1)`; `Q=0` gives zero points.
- Direct power-up edits currently do not add move points (`directPowerUpScoring=false`), though they can change the lowest region count and assistance state.
- Victory score is rounded `(accumulated + 500) * difficultyMultiplier * efficiency`. Multipliers are 1, 1.25, 1.5, 2.
- When allowance `B>S`, efficiency is `clamp(1 + 0.5*max(0,B−moves)/(B−S), 1, 1.75)`. The source has a defined boundary case when `B≤S`.
- Defeat score is rounded accumulated points without the victory multiplier/bonus.
- Score attempt state freezes configuration, reference length, allowance, lowest-region history, assistance and accumulated/final points. Assisted best-score records can be separated from unassisted ones.

For a normal version-2 win, three stars require `moves <= S + floor((B−S)*0.25)`; two stars require `moves <= S + floor((B−S)*0.65)`; other wins get one. Loss gets zero. Player Auto Solver caps earned stars at one. Version-1 restored attempts have their retained older ratio rules; the `.7/.9` fields in LevelRules are explicitly legacy, not the normal current formula.

### 4.4 Signals suitable for a future controller

| Desired observation | Existing signal/state | Limitation / proposed extension |
|---|---|---|
| Color selected | `GameManager.UIChanged`, `SelectedColorIndex`; `AudioSignals.ColorAccepted` after accepted selection. | UIChanged has many causes; audio signal does not carry color/action provenance. Add a typed selection event if precise step receipts are needed. |
| Cube selected | `VoxelBoardManager.VoxelClicked` (`VoxelBoardManager.cs:116,728`). | Picking event precedes move acceptance; can represent targeting or a rejected move. |
| Valid move committed | `PowerUpBoardChanged`, changed `MoveCount`/revision, manager UIChanged; `AudioSignals.FloodStarted`. | Board change occurs before manager finishes counters/checkpoint. Add a manager-level post-commit action receipt for durable tutorial steps. |
| Invalid move attempted | Early-return paths in `SelectColor`/`HandleVoxelClicked`/`RecolorConnectedRegion`. | No general semantic invalid-action event. Power-up UI has failure messaging. |
| Regions merged | `ScoreRegionCount`, scoring attempt before/after/reduction fields. | No standalone merge event with the involved regions. |
| Board state changed | `VoxelBoardManager.PowerUpBoardChanged`, `PowerUpRevision` (`PowerUps/VoxelBoardManager.PowerUps.cs:24`). | Fires for normal moves, direct edits, resets and Undo; needs action classification. |
| Won / lost | `GameManager.State`, `IsResultReady`, `UIChanged`; `AudioSignals.ResultScheduled`. | State changes before cosmetic completion; no tutorial outcome receipt or interception hook. |
| Restart / new level ready | `AudioSignals.RestartRequested`, `LevelReset`, board `StartAnimationChanged`, new attempt ID and manager state. | `ManagerReady` is initial manager startup, not a per-level-ready event. A typed level-ready event would remove inference. |

---

## 5. Camera and mobile input

Sources: `Camera/OrbitCameraController.cs:109–235,238–513,567–626`; `Board/VoxelBoardManager.cs:1394–1510`; `Input/TouchInput.cs`; `PowerUps/OrbitCameraController.Hints.cs`.

- Mouse: left drag orbits; right/middle drag pans; wheel zooms. Both new and legacy branches exist.
- Touch: one-finger movement orbits; two-finger average delta pans; separation delta pinches zoom. Gestures starting over blocking UI are excluded. New Input System is the active project setting.
- Board selection is on pointer release, with a 12-pixel serialized board drag threshold. The code has special handling for a gesture begun on a palette control. Camera tap/double-tap tracking has a different 36-pixel movement threshold, 0.32-second double-tap delay and 80-pixel separation. Double tap resets zoom.
- Camera framing uses bounds, aspect/FOV, pitch/distance limits and clearance. The scene serializes orbit sensitivity .2, pan sensitivity 5, zoom sensitivity 15, pitch −75..75, minimum distance 4, frame padding 1.05 and board-surface clearance 14. Framing can raise the zoom maximum to fit a large board.
- `CapturePersistentState`/`RestorePersistentState` save target position, yaw, pitch, distance and default distance. Restore validates finiteness and clamps to current framing/clearance limits; it is not an unconstrained raw transform restore.
- `GameManager.RefreshUI` (`GameManager.cs:1179`) gates camera input separately from `CanChooseColor`: loading/start animation/pause block it, whereas player solver paint locking does not inherently block camera movement.

**Highlight/focus reuse:** collect a region with `VoxelBoardManager.CollectRegion`, outline with `PowerUpHighlight.Show`, use `OrbitCameraController.TryFindHintView`, `FocusHint`, `IsHintFocusMoving` and `IsHintSelectable`. Hint view search samples exposed faces, evaluates visibility and can adjust yaw/pitch/pan/zoom. `IsHintSelectable` requires the cube to be in the central viewport (x .05–.95, y .23–.78), in front, and actually hit by raycast (`OrbitCameraController.Hints.cs:136`). Manual orbit/pan/zoom cancels an in-progress hint focus and emits `HintFocusInterrupted`.

No public successful-orbit/pan/zoom events or shared last-meaningful-input timestamp exist. A future controller can compare captured camera state, but must exclude auto-framing, hint focus, Undo view restoration and zoom-reset animation; adding explicit user-gesture events is safer.

**Current-block setting:** `MobileUI.SetShowCurrentBlock`/`UpdateMenuCenterpiece` (`MobileUI.cs:355,786`) selects the actual current board as a Main Menu preview instead of the decorative cube cluster. `VoxelBoardManager.ShowMenuPreview` (`VoxelBoardManager.cs:642`) reparents/scales it under the camera at local Y **1.15**, and `RestoreMenuPreview` restores its gameplay transform. This is not a tutorial-selected-cube visualization.

Selective tutorial restrictions are feasible but not a current feature. `SetInputEnabled(false)` blocks an entire board/camera input channel, and UI raycast blockers can block world interaction. Merely disabling a Button can be overwritten by normal availability refresh. A future input policy must distinguish palette actions, target picking and camera gestures, and use ownership/reason tracking rather than multiple controllers toggling one bool.

---

## 6. Smart Hint — detailed inspection

### 6.1 Calculation, results and remaining moves

`PowerUpController.Select(SmartHint)` (`PowerUpController.cs:101–109`) starts private `BeginHint(false)`. The latter captures a `BoardSnapshot`, current captured logical indices and board revision, runs a worker task, and uses `HintService.Calculate` (`PowerUps/HintService.cs:33`).

`HintService` builds the region graph and either validates a cached plan for the same logical indices/current colors (or its next-board colors), or calls `MoveSolver.Solve`. It then adds legal visibility alternatives from `Heuristics.Moves`. Each `HintRecommendation` (`HintService.cs:14–19`) contains target logical index, color index, primary/merging indices, expected connected/new counts, solution length, `winningContinuation`, `optimal`, and an optional cache plan. The plan stores logical targets, colors and current/next color arrays.

**Important limitation:** `HintService.Calculate` is not passed the player's remaining move allowance. A winning continuation can be longer than the remaining allowance. Alternative legal hints explicitly do **not** claim a verified winning continuation. The UI displays best-known finish length versus moves left; it does not filter all hints into budget-fitting victories. Neither `winningContinuation=false` nor solver timeout proves impossibility.

### 6.2 Presentation and charging

`ReceiveHint → PrepareHintView → RevealHint → PayForHint` (`PowerUpController.cs:198–240`) are separate from the pure calculation service but private inside the controller.

- Stale/cancelled results are rejected using state, cancellation token and `board.PowerUpRevision`.
- `TryFindHintView` chooses a representative that can be revealed. The controller shows primary/merging highlights with `PowerUpHighlight.Show`, highlights the suggested palette color through `MobileUI.SetPowerUpPaletteHint`, and focuses the camera.
- It does **not** silently select that recommended paint color. The current asset has `highlightRecommendedPaletteColor=true`, automatic camera rotation enabled, and `autoExecuteRecommendedMove=false`.
- Once the representative is selectable, `PayForHint` calls `GameManager.CommitHintUse` (`PowerUps/GameManager.PowerUps.cs:76`). This marks scoring assisted, records hint usage/achievement state, increments tracked power usage and commits one Smart Hint inventory unit with the checkpoint.
- Failure to calculate/reveal/pay cancels and reports that no hint was used. Payment occurs at usable display, not merely when pressing the button.
- The optional auto-execute branch exists, but is **off in the current configuration**. If later enabled, it can call `ExecuteHintMove` after a preview delay; it is disabled for the free preview path and after focus interruption.

### 6.3 Cancellation, expense and caching

Current settings: 250 ms nominal calculation budget, 1,000 ms maximum, extended search off, 30,000 search-state cap, 16 MB configured search memory, 0.6-second focus, 240°/s maximum focus rotation. These are configuration/search budgets, **not measured mobile timings or hard end-to-end guarantees**. Cancellation, graph work, fallback and scheduling can add cost.

A static `SemaphoreSlim` serializes HintService searches. The manager's level-preparation gate is separate, and the player's Auto Solver checks can also run searches. There is no universal scheduler preventing every solver consumer from overlapping.

`CancelActivePowerUp` (`PowerUpController.cs:242`) cancels/detaches the worker, observes obsolete faults, clears UI/highlights and focus. Board changes invoke cancellation. Navigating/pausing can cancel via manager readiness. Manual camera input interrupts automatic focus; an already shown hint may remain without executing automatically. Cached plans are reused only if logical indices and colors match and the candidate validates. A timeout can fall back to `LegalFallback`; an obsolete worker can still consume CPU briefly while honoring cancellation.

### 6.4 Reuse for free inactivity/tutorial guidance

**Reusable without inventory calls:** `HintService.Calculate`, `LegalFallback`, `RegionGraph.TryBuild`, `MoveSolver.Solve`, `SolverValidator.Validate`, `PowerUpHighlight.Show/Clear`, `VoxelBoardManager.CollectRegion`, camera hint-view/focus helpers, and `MobileUI.SetPowerUpPaletteHint`/instruction helpers.

`PowerUpController.CalculateHintPreview` (`PowerUpController.cs:286`) currently offers a no-stock preview through `BeginHint(true)`. It skips `CommitHintUse`, tracked usage/payment and automatic move execution, **but calls `MarkAchievementAttemptIneligible("Free development hint preview")` in Editor/development builds**. It requires `Ready`, and calculation/presentation are still coupled to controller state. It is unsuitable as an unchanged production tutorial contract.

**Proposed extension:** expose a neutral presentation/request API with a guidance purpose, no payment, no `RecordAchievementHint`, no tracked-use increment, no movement, no development eligibility mark and explicit cancellation ownership. Validate board revision/attempt identity before displaying and again before accepting a step. Gate a validated plan against remaining moves when describing it as a finishing route. Use an inactivity coordinator to avoid requests while another hint, focus, power edit, modal, loading, solver playback or Undo owns the interaction. An advisory hint should not lock normal board input for its full calculation; normal changes should cancel/recompute it. This extension does not exist yet.

---

## 7. All power-up systems

Authoritative sources: `PowerUps/PowerUpController.cs:89–143,173–254`; `PowerUps/GameManager.PowerUps.cs:40–90`; `PowerUps/VoxelBoardManager.PowerUps.cs:24–60`; `PowerUps/PowerUpSettings.cs:8–68`; `Resources/FloodPowerUps.asset`.

### 7.1 Color Swap

- Press its button, then choose a target cube and color in either order. Pressing the selected power again cancels; Escape and `CancelActivePowerUp` also cancel. Palette changes route to the power instead of a normal move.
- Directly recolors **one cube**, not its whole original same-color region. It can split a region or create a useful connection. The captured component is rebuilt around the target afterward.
- A no-change target/color is rejected without spending stock. Current move cost is 0; successful use consumes one Color Swap.
- Target highlighting precedes execution; logical colors commit first, with a roughly .22-second color/scale visual afterward. It does not automatically use the Smart Hint camera focus path.
- A successful edit can win, and a configured nonzero move cost can exhaust a budget. The manager validates readiness, stock, target, remaining cost and settled visuals before a transactional commit.
- Uses `RecordAchievementAction`/power-use tracking, marks scoring assisted via direct power scoring, and affects compatible goal progress according to settings. Default direct point gain is off. All changes/fees are checkpointed; failed persistence rolls gameplay back.

### 7.2 Smart Hint

- Press to calculate, reveal, highlight and focus; current behavior recommends rather than executes.
- Consumes one Smart Hint only once a usable hint is displayed; costs no move.
- It marks assistance and records hint-use statistics/achievement receipts through `CommitHintUse`.
- Cancellation before usable display avoids payment. Cancellation after payment does not refund it. Hint UI/worker state is not restored after application restart; the inventory/usage checkpoint is.
- Detailed failure, caching, camera and neutral-guidance limitations are in section 6.

### 7.3 Color Blast

- Same target/color selection flow as Swap.
- Directly recolors the selected cube plus its existing **six face-adjacent neighbors**, at most seven cubes. It is not a radius flood or diagonal blast; edge/missing neighbors reduce the set.
- Rejects when no target color changes. Current move cost is 0; successful use consumes one Color Blast.
- Main cube transition is .2 seconds; neighboring visuals use a .07-second delay with the configured blast duration (default .32 seconds). Region connectivity is recomputed after direct logical colors change.
- Cancellation/transaction failures, assistance, achievement receipts and default goal/scoring restrictions follow the direct-edit path, with one Undo snapshot of the pre-edit state.

### 7.4 Undo

- Separate button beside the power-up row, immediate activation; no color/target selection.
- Consumes one Undo when a valid prior snapshot is durably restored. Restores the previous move count (so ordinary move allowance is given back), score/state described in section 8, and animates camera return then reverse recolor.
- Requires a settled, playing, interactable level, valid snapshot and stock. Cannot be used after a terminal win/loss through the current gate.
- A failed transaction does not apply the restore; an accepted one is already durable before cosmetics. Normal navigation/app lifecycle completes an in-progress restore immediately.
- Usage remains recorded; prior paid hints/powers stay spent. Empty stock routes to the same replenishment UI when selectable.

### 7.5 Auto Solver

- A separate inventory/service and gameplay button, **not** an additional `PowerUpKind` enum entry. It shares the underlying durable store/economy transaction architecture.
- The button is shown only with stock, is hidden at zero, carries no in-game count label, and is enabled only for a validated plan fitting remaining moves. It shakes/pulses only while available via `AutoSolverButtonAttention`.
- Press → confirmation → validated playback → one inventory unit paid just before its first move. No target/color input is required from the player. Camera orbit/pan/zoom remain available while paint input is solver-locked.
- Per-move checkpointing, technical refunds, sticky assisted state, restricted rewards and resume are detailed in section 9.

### 7.6 Common restrictions, economy and tutorial observability

`PowerUpController.Ready/CanSelect` (`PowerUpController.cs:30–31`) combines settings, manager state, settled visuals, custom allowance and visible gameplay HUD. Active hints/targeting/execution, settings changes, board changes and pause transitions interact with this state machine. Zero stock usually opens `MobileUI.OpenEconomyReplenishment`; purchase itself does not demonstrate/use a power.

Success can currently be inferred from a successful `CommitPowerUpRecolor`/`CommitHintUse`/`UndoLastMove` return, committed inventory revision, per-attempt `PowerUpsUsed`, achievement action receipts and board revision. `PowerUpController.Changed` is a general state/UI event, not a public typed successful-use event. Auto Solver has its own activation ID/assistance state. A tutorial coordinator should consume a post-commit semantic receipt rather than advance on a button press or selection highlight.

**Temporary tutorial allowance:** `PowerUpInventory.Commit(kind,after,free:false)` has a low-level `free` parameter (`PowerUpInventory.cs:90`), but gameplay commit methods still validate real availability, increment stats and apply assistance. No per-tutorial allowance ledger or source-aware use policy exists. Development unlimited mode and `Add`/refill are not substitutes: they affect eligibility/provenance or permanent inventory and can create farming/recovery ambiguity. A future allowance must be persisted and consumed with the same action checkpoint, survive restart, be bounded per demonstration and explicitly control statistics/rewards.

**Per-button visibility:** the first three are fixed references in `PowerUpBar`; hiding individual Button GameObjects is possible, but the prefab has an authored `HorizontalLayoutGroup`, so remaining buttons can reflow. The bar's refresh writes interactability and child visuals every update/change (`PowerUpBar.cs:38–50`); a tutorial's one-time disabled flag would not be durable. Undo's `LateUpdate` writes its own availability. Auto Solver's refresh explicitly changes its GameObject active state based on stock. A persistent tutorial visibility/availability policy needs to participate in those refreshes. Previously introduced powers staying available is not currently level-index-driven.

---

## 8. Undo — exact restoration and limitations

`PowerUps/GameManager.Undo.cs:14–24` defines `UndoMove`; `CaptureMoveUndo`, `CommitMoveUndo`, `UndoLastMove`, `PlayUndo` and `CompleteUndoImmediately` are at lines 35,42,44,91,99.

| State | Current Undo behavior |
|---|---|
| Cube colors / active component / coverage / starting marker | Previous board snapshot restored in place; saved captured/covered flags and current-player color restore membership. Connectivity/scoring caches are invalidated/rebuilt. |
| Selected paint color | Previous selected-color index restored. |
| Moves / remaining moves | Previous move count restored; remaining is recomputed from the same allowance. A zero-cost direct edit can restore without increasing remaining moves. |
| Score / scoring history | Previous score and scoring attempt restored, then marked assisted. Low-water/farming scoring history is part of the snapshot. |
| Progress bar | Derived again from restored board coverage; no independent tween timeline is restored. |
| Optional goals | Previous goal attempt snapshot restored. |
| Power effects | Colors produced by the previous Swap/Blast can be undone. Permanent stock and paid-use counts are not refunded. |
| Achievement state | Local attempt state is restored with monotonic receipts/capture credits and power uses retained; Undo gets its own receipt. Already granted global achievements are not undone. |
| Camera | Previous target/yaw/pitch/distance/default-distance restored, with a .35-second return before reverse board visuals. |
| Timer | **Not rewound.** `UndoMove` has no elapsed-time field; current elapsed session time continues. |
| Previous history | **One snapshot only.** Performing Undo clears it; there is no multi-step Undo stack or redo. |

Normal successful recolors and successful direct Swap/Blast edits capture the prior action. Paint selection and hint display do not independently create Undo entries. The full last-entry object and `hasUndoMove` are saved in `SessionSaveData`, so Continue can restore that entry (`GameManager.cs:1281,1365`).

The restored checkpoint is written before camera/reverse effects (`GameManager.Undo.cs:81–89`). On background/focus loss/quit/navigation, `CompleteUndoImmediately` completes logical/visual restoration instead of saving a half-reversed board.

**Level-5 teaching constraints:** demonstrate Undo before win or exhaustion; do not assume it reverses a paid power-up fee, a hint display, lifetime achievements, elapsed time, or more than one action. A future tutorial step must distinguish the durable restoration from the later end of camera/reverse animation.

---

## 9. Auto Solver — player and development versions

### 9.1 Acquisition and eligibility

`Persistence/AutoSolverInventory.cs` delegates to the same durable inventory store, with separate solver count/development-source tracking. Starting stock is **0** in `FloodEconomy.asset`, and config validation requires zero starting Auto Solvers. `MobileUI.AddDevelopmentAutoSolver` (`UI/Mobile/MobileUI.Development.cs:217`) adds a development unit. Hidden guaranteed rewards are supported by economy rules, but no explicit serialized guaranteed-solver override was found in the current achievement definition assets. Do not assume that a normal new player will already obtain a solver before level 6.

The current ad configuration declares two ads per solver, but no functioning ad award path exists; see section 10. Auto Solver cannot be bought with coins/diamonds or replenished in-game as an ordinary power-up.

`MobileUI.AutoSolver.cs:39–89` hides the gameplay button without stock, debounces board analysis by .12 seconds, and caches a plan by board revision/move count/attempt ID. It can reuse a validated initial plan at move zero, otherwise searches asynchronously. A button can be unavailable because a bounded search did not find a fitting plan; this is not a proof of impossibility.

### 9.2 Activation, playback and interruption

`OpenAutoSolverConfirmation/ConfirmAutoSolver` (`MobileUI.AutoSolver.cs:97–115`) require HUD visibility, readiness, stock and a fitting plan. `StartEconomicSolver(false)` and `RunDevelopmentSolver` (`MobileUI.Development.cs:73–184`) cancel active power targeting, lock player paint input and use the real move pipeline.

Before playing, they validate snapshot, winning sequence, remaining moves and current board identity. Logical targets and color sequence are derived from the validated region plan. At the first move, `GameManager.BeginEconomicSolver` invokes `EconomyService.BeginSolver` (`EconomyService.cs:214–233`), which durably consumes **one** unit and journals activation/checkpoint/plan together. Calculation failure before activation spends none. Subsequent moves call `ExecuteEconomicSolverMove`, wait for readiness/visual settling and a .4-second interval, then verify move acceptance.

Technical failures can refund once via `EndSolver(activation,true)`; ordinary stopping/abandoning is not a technical refund. Closing/Home suspends an unfinished paid activation, preserving its stock deduction and plan. Continue restores a pending activation and resumes its remaining sequence without charging again (`EconomyService.cs:206–252`; `GameManager.Economy.cs:31`; `MobileUI.Development.cs:68`). The plan is revalidated against the restored board. `autoSolverUsed` remains sticky even if activation is later ended/refunded; do not assume a technical refund makes the attempt unassisted.

### 9.3 Completion policy and development tools

`EconomyAttempt.Eligible` excludes development and player solver attempts from normal monetary rewards. `NormalCompletionEligible` excludes player Auto Solver specifically (`Economy/Core/EconomyModels.cs`, `EconomyAttempt`).

| Path | Current completion behavior |
|---|---|
| Manual ordinary play | Earned stars, compatible goals, normal score/achievements and normal economy eligibility. Ordinary paid power-ups can mark assistance and affect achievement filters. |
| Player Auto Solver button | Next-level completion can advance, at most one star, no ordinary optional-goal credit/monetary performance rewards, restricted completion-only achievement handling when configured; sticky assisted attempt. |
| Development Tools solver | No player solver consumption; full earned stars/goals/performance achievement simulation; development monetary provenance prevents real performance payout. |
| Editor Auto Solver | Uses adapter calls into actual gameplay and marks development-testing provenance; same ordinary performance progression intent, separate Editor controls/analysis budgets/history. |

`AchievementService.RecoverCheckpointCore` (`AchievementService.cs:137–168`) preserves these distinctions during recovery. They are not interchangeable switches for free tutorial demonstrations.

### 9.4 What “stuck” can and cannot mean

Available evidence includes elapsed time, move/remaining count, `ScoreRegionCount`, active component size, repeated `AchievementLevelRecord.failures`, action reduction/zero-progress history, a hint's expected capture/solution length and a solver result's validation/optimality/search limits. The Editor summary records attempts, outcomes, moves and timings, but it is not a runtime player-struggle service.

There is no built-in inactivity/struggle detector. A validated solution of length ≤ remaining moves demonstrates a route. A best-known solution longer than remaining moves is **not** proof that no shorter route exists. Timeouts, cancellation, state/memory limits, inaccessible hints and heuristic failure likewise do not establish unsolvability.

**Proposed extension:** suggest Auto Solver through contextual instruction UI after meaningful struggle evidence, excluding paused/background/reading/focusing states. Do not automatically confirm, activate, grant stock, spend a solver or label a bounded search failure as an impossible board. Introducing the control at level 6 with zero stock requires an explicit tutorial presentation/allowance policy; the current normal visibility rule would hide it.

---

## 10. Economy and inventory

### 10.1 Implemented values

These are serialized values in `Assets/FloodFill/Resources/FloodEconomy.asset`, interpreted by `EconomyService`/`EconomyRules`, rather than values inferred from UI art or old plans:

| Item | Fresh-install amount | Maximum stock | Coins per +1 | Diamonds per +1 |
|---|---:|---:|---:|---:|
| Coins | 200 | 9,000,000,000,000,000 balance | — | — |
| Diamonds | 5 | 9,000,000,000,000,000 balance | — | — |
| Color Swap | 3 | 99 | 60 | 2 |
| Smart Hint | 3 | 99 | 80 | 4 |
| Color Blast | 3 | 99 | 120 | 7 |
| Undo | 3 | 99 | unavailable | 2 |
| Auto Solver | 0 | Int32.MaxValue | unavailable | unavailable |

Normal numbered rewards (`Economy/Core/EconomyRules.cs:33–48`):

- First completion coins: Easy 20, Medium 30, Hard 40, Expert 60.
- Each newly achieved star: 5 coins. The first completion includes its newly earned stars; replay improvements pay only additional stars.
- Each new goal ID earned on that numbered level: 1 diamond, once.
- Repeat same-or-worse results do not repeatedly pay. Excess level currency is recorded as owed and drains when capacity permits.
- Economy eligibility excludes development/testing and player Auto Solver attempts. Visible best progression and payable progression are tracked separately to avoid later payouts for test-only stars/goals.
- Custom levels do not satisfy the numbered first-completion reward path.

Achievement default templates: three-tier rewards are 15 coins, then 30 coins +2 diamonds, then +2 diamonds +1 random regular power-up; two-tier rewards are 15 coins, then +2 diamonds +1 random regular power-up; single-tier rewards are +2 diamonds +1 random regular power-up. Individual tier overrides/legacy explicit rewards can replace templates. The random pool is Color Swap/Smart Hint/Color Blast/Undo at weights 25/25/25/25; Auto Solver is excluded.

A resolved achievement reward snapshot is frozen by profile/tier identity using a deterministic hash before claim. Pending rewards live in the economy ledger. A claim either fits the full reward and commits, or remains pending; claims do not silently discard over-capacity stock. Auto Solver grants are allowed only in explicit hidden-achievement rewards, with validation of regular-vs-hidden reward contents. **No explicit guaranteed-solver override was found in the current serialized definition assets**; the architecture supporting one is not evidence that a fresh player currently receives one.

### 10.2 Initialization and transaction architecture

`PowerUpInventory.Ensure` (`PowerUps/PowerUpInventory.cs:38`) loads primary/backup inventory, migrates supported legacy quantities, or creates configured starting stock. `EconomyService.Ensure` (`Economy/Runtime/EconomyService.cs:24–50`) validates config, initializes starting wallet/profile ID and seeds historical reward baselines so legacy completion is not automatically repaid. This happens as services/UI initialize; it is not postponed until the first tutorial move.

Inventory, wallet, pending achievement rewards, monetary progression receipts and solver activation share the inventory store. `TransactEconomy` (`PowerUpInventory.cs:159`) clones the store before mutation, increments a revision and writes via temp/replace with backup; failed mutation/write restores the previous in-memory store. Purchases use current revision and a unique active offer token to prevent stale/duplicate purchases. Paid power/solver actions journal a complete pending gameplay checkpoint before the session is acknowledged, so a crash between inventory and session writes can be recovered.

`EconomyService.ClaimAll` (`EconomyService.cs:98`) claims the selected snapshot IDs in one transaction. Capacity or write failure rolls the whole batch back. The separate rewards-only popup adds same-kind quantities before display; individual achievement cards still open tier rewards. Both use the same ledger and payout protections.

### 10.3 Advertisements: implemented versus planned

`EconomyUI.Initialize`/`RefreshPurchase` (`Economy/UI/EconomyUI.cs:49,160`) explicitly set `watchAd.interactable=false`. The source includes artwork, animated ad-icon attention and text placeholders, but no rewarded-ad SDK callback, award receipt, daily counter, completion tracking or working watch-ad grant.

`FutureAds` contains settings: regular reward amounts, Undo first/next reward amounts, two ads per solver, per-kind daily limits `[5,5,3,5,4]`, shared daily limit 15 and UTC reset hour 0. They are configuration-only. No current runtime ad-grant wiring was found on the Main Menu; the `AddAutoSolverButton` found in the Canvas is wired to `AddDevelopmentAutoSolver`, not a rewarded ad. Installing Purchasing does not implement those features.

**Tutorial consequence:** zero solver stock at level 6 is a real expected state. A neutral introduction could display a tutorial-specific explanation/disabled affordance, and a future limited demonstration could use a persisted tutorial allowance. Neither should pretend that an ad is available or grant permanent solver stock simply to show the control.

### 10.4 Avoiding tutorial economy/statistic exploits

A tutorial must not call ordinary purchase, `PowerUpInventory.Add`, developer refill or the normal paid hint display merely to guide a player. It needs a future explicit action context/allowance policy:

- Identify a specific tutorial demonstration and its bounded remaining allowance.
- Consume allowance and save resulting board/step together through the existing durable transaction boundary.
- Record whether the action is tutorial-only, without treating it as development or player consumable Auto Solver.
- Make replay/recovery idempotent by demonstration/action ID, not by awarding stock again whenever a step is shown.
- Define whether tutorial levels count toward normal completion, stars, goals, currency and achievements. The current reducers will otherwise count compatible normal actions automatically.
- Keep advertisement counters unchanged until a real ad receipt exists; a tutorial demonstration must not fabricate that receipt.

No such tutorial context/allowance is implemented. The fixed victory labels `+100`/`+5` (`UI/Results/VictoryPopup.cs:52`) are presentation placeholders and must not be used as an economy authority.

---

## 11. Achievements and optional goals

### 11.1 Current catalog and event pipeline

The current serialized achievement database references **112 definitions**, of which **101 are enabled**, representing **209 enabled tiers**; **7 enabled definitions are hidden**. Counts were obtained by reading database references and the linked definition assets, not by trusting a screenshot or previous catalog document. Disabled definitions can still have durable pending rewards displayed by the reward UI.

`AchievementEngine` (`Achievements/Core/AchievementEngine.cs:45–62`) indexes enabled definitions into Catalog, Win, Action, Outcome, Time, Day and Meta event families. `GameManager.Achievements.cs` probes accepted moves/direct edits, constructs per-attempt metadata and action sequences, tracks paid hints/followed hints, and updates final score/moves/time/goals. `AchievementService.RecoverCheckpointCore` (`AchievementService.cs:137`) deduplicates/replays receipts from session checkpoints and handles terminal completion.

Current functionality includes numbered/category completion and difficulty/size collections; capture/merge/region-reduction metrics; action and power-kind uses; hint-following; win/failure/replay conditions; move efficiency; speed and time; score peaks/totals; streak/day metrics; hidden/meta achievements and optional-goal completion. Filters in `AchievementModels.cs:52–87` can restrict scope, replays, power use, win, stars, goals, time, moves, finishing action and improvements. Tutorial actions passing through ordinary gameplay will reach these reducers unless explicitly distinguished.

`CommitHintUse` records Smart Hint as assisted usage. Direct Swap/Blast and Undo also have action receipts. Guidance that only calls the calculation/presentation primitives does not inherently execute a normal gameplay action, but the existing development-preview helper can mark eligibility false. Adding a tutorial bool only to the UI would not protect reducer/recovery paths.

### 11.2 Goals: generation, evaluation and rewards

`SecondaryGoalGenerator.Trace/Generate` (`Goals/SecondaryGoalGenerator.cs:15–89`) simulates a within-budget winning witness, creates difficulty/board-dependent candidates and chooses up to three weighted, family-diverse goals. Candidate generation has a time/count bound. Speed goals use a human timing estimate, not a proven human completion time. The exact definitions are saved with the numbered level.

The ten goal types are Move Saver, Final Color, Big Capture, Quick Start, Combo Capture, Speed Run, Limited Color Usage, Final Sprint, Fast Expansion and Final Color Efficiency (`Goals/SecondaryGoalModels.cs:7`). `SecondaryGoalTracker.SelectColor/Move/PowerUpChange/Complete` (`SecondaryGoalTracker.cs:22–94`) counts selections, updates progress/deadline failures and only awards successful outcome goals on a win. Default direct-power settings do not satisfy Big Capture/Combo as ordinary moves; some progress/deadline/finishing conditions still update after a power edit. Undo restores the prior local attempt snapshot.

Goal IDs earned on a numbered level persist separately from stars and use cyan filled/unfilled diamonds. Goal completion can contribute achievements and one-time diamond rewards. The custom path has no numbered definition/goal tracker by default.

**Potential tutorial conflicts:** a scripted final color can oppose a generated Final Color goal; deliberate exploration or camera teaching can exceed a Speed Run estimate; requested repeat color changes can fail Limited Color Usage; an intentional mistake/Undo can affect capture/deadline progress. A solver witness proving a goal is attainable does not prove that the planned tutorial route satisfies it. Future tutorial definitions should deliberately author/omit compatible goals or explicitly define how goal systems behave during onboarding; silently rewriting existing immutable normal goals is unsafe.

### 11.3 Notifications and reward popups

`AchievementNotifications` (`Achievements/UI/AchievementNotifications.cs:93–115`) queues up to the configured eight notifications; display duration is 3 seconds with .22-second animation. It defers during terminal board reveal and victory intro, but has **no tutorial-blocking/suppression token**. Content unlock messages have a separate delayed queue; immediate progression messages can be shown directly. Any press after the notification's initial frame dismisses it (`104,117–133`). The notification is presented above normal screens with its overlay configuration. A tutorial action could dismiss a notification and still be processed by normal input, so future guidance must coordinate which input, if any, is consumed.

Achievement reward popups are manually opened in the Achievements screen. `EconomySafeForRewards` requires that screen and a ready manager (`Economy/Runtime/MobileUI.Economy.cs:8`). Startup/achievement unlock does not automatically open a reward claim modal. Individual cards open highest unclaimed tier first, support previous/next tier browsing, actual progress connectors and claimed text. The top Rewards button opens `AchievementRewardsSummary`, showing aggregated pending items and Claim All. Outside-click/close preserves pending rewards; successful claim triggers `RewardFlight` animations.

**Reuse/extension:** existing queues, `DismissCurrent`, notification feature settings, victory-animation guards and economy modal pause holds are useful primitives. A future scoped tutorial presentation lock should defer rather than discard notifications and should cover content messages too. Do not globally turn `enableNotifications` off on the shared ScriptableObject or mark all notifications seen as a workaround. Introduce tutorial action provenance into manager checkpoints and reducer decisions if demonstrations should not earn ordinary statistics; no tutorial-specific discriminator currently exists.

---

## 12. Gameplay persistence and Continue — critical findings

### 12.1 Existing stores

| Store | Current path / authority |
|---|---|
| Session | `ProfilePaths.PersistentPath/flood-fill-3d-session-v1.json`; `Persistence/SessionPersistence.cs:83–100`. |
| Numbered definitions | `ProfilePaths.PersistentPath/numbered-levels-v1/{mode}_{difficulty}_{level}.json`; `Goals/NumberedLevelPersistence.cs:25`. |
| Inventory + wallet + claims + pending checkpoint + solver activation | `ProfilePaths.PersistentPath/power-up-inventory-v1.json`, `.bak`, `.tmp`; `PowerUps/PowerUpInventory.cs:29`. |
| Achievements | Default `ProfilePaths.PersistentPath/flood-fill-achievements-v1.json`, backup/temp; configured filename is sanitized to its leaf by `AchievementService`. |
| Progression/best scores/unlocks/notices | `PlayerPrefs` key `ProfilePaths.Key("FloodFill3D.LevelCatalog.v1")`; `Progression/LevelProgression.cs:13`. |
| Selection/settings/legacy state | Other PlayerPrefs keys for custom mode/size/difficulty, current-block/FPS/audio, campaign and legacy solver inventory. |
| Editor solver summary | Project `UserSettings/FloodFillSolverSummary.json` plus backup/temp, not a runtime tutorial save. |
| Isolated Editor profiles | `ProfilePaths.TestBase` under `UserSettings/FloodEconomyTests`; selected SessionState routing adds a preference-key prefix. |

Normal `ProfilePaths.PersistentPath` is Unity's application persistent-data directory. No player's actual external save files were opened or changed for this audit. This report describes formats and code behavior, not the current player's balances/history.

### 12.2 Saved-state inventory

Here “fully saved” describes the represented logical state once a successful checkpoint exists. It does not imply that every physical process-kill timing is recoverable.

| Requested state | Status | Exact representation / limit |
|---|---|---|
| Level identity | Fully saved | Numbered level/mode, difficulty, legacy campaign identity, attempt IDs; definition ID/hash in related stores. |
| Game mode | Fully saved | `selectedBoardMode`, numbered mode and campaign flags; note distinct ID spaces. |
| Difficulty | Fully saved | Integer enum index; scoring/allowance snapshot also retained. |
| Board size | Fully saved | Selected size and width/height/depth. |
| Seed | Fully saved | `board.generationSeed`; numbered definition has seed/generation parameters. |
| Exact cube positions and colors | Fully saved logically; partial presentation | Occupied integer coordinates and color indices. World transforms, voxel prefab dimensions/gap/materials and visual tween positions are reconstructed from current assets. Palette RGBA is in numbered definitions, not a standalone palette field in session/custom save. |
| Selected paint color | Fully saved after checkpoint | `selectedColorIndex`; selection-only saves are debounced .15 seconds. |
| Selected connected region | Saved as membership; targeting partial | `captured` flags/current-player color and starting marker restore the active component. No arbitrary active power-up hover/target/representative selection is saved. |
| Move count | Fully saved | `moveCount`; one Undo snapshot can preserve previous count. |
| Remaining moves | Derived, fully reconstructible | `currentMoveBudget−moveCount`, not an independent mutable number. |
| Score | Fully saved | Score plus `ScoreAttempt` accumulated/final/lowest-region/configuration data. |
| Gameplay elapsed time | Fully saved at checkpoints | `elapsedSeconds`; time since the last successful save can be lost on an abrupt kill. |
| Fill/progress | Derived | Captured/covered voxel flags; bar amount/tween is recalculated. |
| Goal definitions | Fully saved in separate definition | Numbered definition's goals, witness and versions. Session relies on that definition; it does not embed another complete goal-definition array. |
| Goal progress | Fully saved when valid | `secondaryGoalAttempt`; missing/inconsistent legacy attempt data can disable historical partial-goal credit rather than fabricate it. |
| Power-up inventory | Fully saved in separate store | Quantities, revision and source tracking, independent of the session's per-attempt usage. |
| Active power-up selection | Not saved | `SelectedKind`, `Target`, `TargetColor`, targeting state, displayed hint and focus are transient. |
| Undo history | Partially saved | One `UndoMove` plus `hasUndoMove`; not a stack. |
| Camera position | Reconstructible/clamped | Target/pivot position and orbit state; no raw independent camera transform timeline. |
| Camera rotation | Reconstructible/clamped | Yaw/pitch, not a raw quaternion for every visual transform. |
| Camera zoom | Saved/clamped | Distance/default distance, constrained on restore. |
| Auto Solver assistance | Fully saved logically | Sticky attempt flags and activation ID; pending activation includes original move offset, logical targets and colors. |
| Pending animations | Not saved as timelines | Logical colors/state are saved. Resume reconstructs steady visuals and plays entry presentation. Undo is completed before lifecycle saves. |
| Pending transactions | Journaled | Inventory store can hold an unacknowledged complete session and revision; wallet/claims/solver state is committed in that store. |
| Open panels | Not saved | No pause/settings/goals/confirmation/modal stack in session; startup uses Main Menu. |
| Tutorial state/allowances | Not present | No tutorial fields in `SessionSaveData`, inventory journal or startup router. |

Schema evidence: `Persistence/SessionPersistence.cs:10–77`; creation in `Gameplay/GameManager.cs:1350–1380`; restoration at `1225–1283`; `Goals/SecondaryGoalModels.cs`; `PowerUps/GameManager.Undo.cs`.

### 12.3 Save timing and recovery

- Accepted normal nonterminal move: immediate `SaveSession` (`GameManager.cs:418`); terminal actions save in `ScheduleResult` and again after result reveal.
- Palette-only selection: coalesced .15-second save (`Gameplay/GameManager.InputResponsiveness.cs:16–18`).
- Direct power-up, paid hint, Undo and player solver activation: durable inventory transaction plus checkpoint. Some action flows save again after committing/rendering.
- Home/navigation/return: save or suspend relevant attempt/solver state. Completing Undo before navigation prevents a half-restored logical state.
- Application pause: sets timer-suspended state, completes Undo and saves (`GameManager.cs:1481`). Focus loss and quit also complete Undo/save (`1492–1504`). `OnDestroy` attempts a final save. These callbacks are best-effort and are not guaranteed on OS termination.
- Camera-only movement is not itself an immediate-save event; it is captured by the next normal/lifecycle checkpoint.
- Achievement persistence has configurable debounce (current asset: 2 seconds), completion/pause/exit flushes and receipt recovery.

`PowerUpInventory.RecoverPendingSession` compares journal/checkpoint revisions and replays an unacknowledged session if needed (`PowerUpInventory.cs:141`). Acknowledgment reconciles outcome/goal/score/economy/achievement receipts before clearing pending state. This is important for a power-up win interrupted before ordinary result bookkeeping finishes.

**Session write limitation:** `SessionPersistence.Save` writes a temp file and then uses `File.Copy(temp, SavePath, true)` (`SessionPersistence.cs:120–134`), not an atomic replace-with-backup. `TryLoad` reads the primary session, not a general temp/backup recovery chain. A hard kill during primary replacement is therefore a recovery risk for ordinary session writes; the inventory pending-session journal can rescue covered paid transactions, but does not make every ordinary save atomic. This is a source-level risk, not an observed crash in this audit.

Inventory and achievement stores do use primary/backup recovery and temp/replace writes. If existing supported data cannot be recovered, writable state is disabled/preserved rather than silently granting a new wallet or overwriting evidence. Numbered definitions validate hashes/versions/trace metadata and preserve bad files; explicit restart can archive/replace an unreadable definition. Continue excludes malformed, fully captured, out-of-moves or terminal sessions. No universal automatic upgrade path for an arbitrary future incompatible schema exists.

### 12.4 Future tutorial extension to this model

**Proposed, not implemented:** extend the existing session/attempt structure with a versioned tutorial payload, rather than create an independent competing tutorial-save file. It could carry started/completed status, tutorial definition/version and level identity, current step ID, completed-step IDs, introduced-power mask, demonstration receipts and remaining tutorial allowances. Install-wide completion/migration metadata can be associated with the existing profile/catalog, but must reconcile with the attempt payload.

Critical ordering requirements:

1. Determine the accepted action's next tutorial step/allowance result **before** creating the same post-action checkpoint that contains its board/inventory effects.
2. Include that payload in journaled power-up/Undo/solver transactions, not only in a later UI callback or a separate PlayerPrefs write.
3. Restore the validated board/attempt first, then the corresponding tutorial state, then recreate instruction/highlight UI after readiness. UI presentation must be idempotent and must not grant or consume anything merely by reappearing.
4. Use stable semantic step IDs and explicit definition versions; array index alone is fragile after tutorial content changes.
5. Reconcile disagreement by durable action IDs/revisions, rather than replaying the previous paid action to “catch up” the tutorial.
6. Decide how tutorial progress interacts with Undo. Current Undo snapshots do not include tutorial state, and not every completed teaching step should necessarily be rewound when a move is undone.

Closing during a normal wave preserves logical end colors, not visual phase. Closing during Undo can restore the already committed pre-action state. Closing during a paid hint can preserve spent usage without restoring the visual hint; a free tutorial presenter should safely recompute it. Closing during unfinished targeting discards target/color mode, not a paid completed action. Closing during loading can occur after the old session was deleted and before a new board checkpoint exists (`GameManager.cs:484`); a durable tutorial launch intent/level-ready transition will be needed. Paid solver Continue is already special-cased; a tutorial must retain its assistance/activation policy while restoring the tutorial step. None of these cases currently has tutorial-state reconciliation.

---

## 13. UI architecture and available assets

### 13.1 Authored screens and control paths

The UI is based on `Assets/FloodFill/Prefabs/UI/FloodFillCanvas.prefab`, a `MobileUI` controller and a `SafeArea` child. Most screen prefabs contain a `Content` frame and `UIFit` scaling component. Nested prefab instances are part of the authored hierarchy; runtime code uses serialized references rather than rebuilding the whole Canvas.

The following paths are **source-prefab paths**. Prefix them with the actual Canvas/SafeArea instance when locating scene controls. Nested instances and saved scene overrides can alter their effective positions; final appearance requires runtime/Editor visual inspection.

| Screen/control | Prefab and relevant hierarchy | Controller |
|---|---|---|
| Main Menu | `Assets/FloodFill/Prefabs/UI/MainMenu.prefab`; `MainMenu/Content/MenuButtons/{PLAYButton,CONTINUEButton,CUSTOMButton,SETTINGSButton,ACHIEVEMENTSButton}`. | `MobileUI`, `UIActionBinding`, currency/notification bindings. |
| Levels | `.../UI/LevelSelectionPanel.prefab`; `LevelSelectionPanel/Content/Header/HomeButton`, `Content/LevelGrid`, `Content/ProgressPanel`, `RestartConfirmation/Content/Card/{Continue,Back}`. Top-right legacy pause graphics remain in the source hierarchy but are not the intended live Levels pause control. | `LevelSelection`, `LevelButton`, `UIState`. |
| Custom | `.../UI/GameSetup.prefab`; `GameSetup/Content`, framed mode/size/difficulty choices, `CustomHomeButton`, Start/Back. | `MobileUI`, `UIActionBinding`, `ContentLockState`. |
| HUD | `.../UI/GameplayHUD.prefab`; `GameplayHUD/Content/{HOMEButton,PAUSEButton,MOVESCard,ElapsedTimeCard,SCORECard,ProgressTrack/ProgressFill}`. | `MobileUI`. The legacy field name `captured` binds elapsed time. |
| Palette | HUD's authored six color Buttons / dock, referenced through `MobileUI.colorButtons`. Exact object names can be label-based; use references, not color order inferred from hierarchy. | `MobileUIBindings`, `ColorButton`, palette hint outlines. |
| Swap/Hint/Blast | `.../UI/PowerUpBar.prefab`, nested in HUD Content; fixed three Button references, quantity/icon/label children, authored horizontal layout. | `PowerUpBar`, `PowerUpController`, `UIState`. |
| Undo | `GameplayHUD/Content/UndoButton/UndoIcon`, quantity badge alongside the row. | `UndoButton`, `GameManager.Undo`. |
| Auto Solver | `GameplayHUD/Content/GoalsUI/AutoSolverButton/AutoSolverIcon`; `.../UI/AutoSolverConfirmation.prefab`. | `MobileUI.AutoSolver`, `AutoSolverButtonAttention`. |
| Optional goals | `GameplayHUD/Content/GoalsUI/GoalsTrigger`; `GoalsUI/FloatingGoalsPanel/GoalsContainer/GoalRow1..3/GoalDiamond`. | `SecondaryGoalsUI`, `GoalDismissRaycast`. |
| Existing instruction | HUD TMP instruction text located by `MobileUI.EnsurePowerUpUI`, with the touch-hand decoration. `SetPowerUpInstruction` and `RestorePowerUpInstruction` reuse it. | `PowerUps/MobileUI.PowerUps.cs:10–35`. |
| Pause | `.../UI/PauseMenu.prefab`; authored Resume/Restart/Settings/Home-type actions. | `MobileUI`, `UIActionBinding`; Home has its own confirmation. |
| Settings | `.../UI/Settings.prefab`; audio/current-block settings and development-tools navigation. | `MobileUIAudio`, `MobileUI`, development partial. |
| Development tools | Authored `DevelopmentTools` inside the Canvas rather than a separate screen prefab in the enumerated UI set. Includes solver controls, FPS toggle, refill and `AddAutoSolverButton`. | `MobileUI.Development`. |
| Victory | `.../UI/VictoryPopup.prefab`; `VictoryPopup/Content/PopupCard`, Statistics, CoinRewardCard, GemRewardCard, NextLevel, Replay, BottomActions/Home and Levels. | `VictoryPopup`, `MobileUI`; actual rewards are separate economy logic. |
| Defeat/fallback results | `.../UI/GameResults.prefab`; `GameResults/Content/ResultActions`, including RestartSlot/LevelsSlot and result actions. | `MobileUI`, `ResultButtonSlot`. |
| Loading/recovery | `.../UI/LoadingScreen.prefab`, saved-level replacement confirmation/retry/back controls. | `MobileUI.SaveRecovery`, `GameManager`. |
| Home confirmation / instructions | `.../UI/HomeConfirmation.prefab`, `.../UI/HowToPlay.prefab`. | `MobileUI`. |
| Purchase popup | `.../UI/Economy/PowerUpReplenishment.prefab`, under `EconomyUI.prefab`; Panel/currency balances/coin-diamond-ad controls/Close. | `EconomyUI`, `ReplenishmentPanel`, `AdIconAttention`. |
| Individual tier claim | `.../UI/Economy/AchievementRewardPopup.prefab`; Panel, Tiers, tier connector fill, Rewards, Claim and Close. | `AchievementRewardPopup`, `EconomyUI`. |
| Aggregate rewards | `.../UI/Economy/AchievementRewardsSummary.prefab`; Content/Panel/Rewards, ClaimAll and Close; no achievement-detail content. | `AchievementRewardsSummary`, `EconomyUI.RewardsSummary`. |
| Achievements | `.../UI/Achievements/AchievementScreen.prefab`, card prefab, category/status dropdowns, pending Rewards button. | `AchievementScreen`, pooled `AchievementCard`. |
| Notifications | `.../UI/Achievements/AchievementNotification.prefab`, menu indicator and overlay canvas behavior. | `AchievementNotifications`. |

No dedicated tutorial overlay, click-through spotlight hole, pointer animation controller, tutorial progress strip or tutorial step prefab was found.

### 13.2 Existing assets suitable for a future tutorial

| Use | Existing asset path / binding |
|---|---|
| Touch/hand pointer | `Assets/Images/Icons/touch_hand_icon_512.png`; `FloodUISkin.asset` key `Touch`. |
| Arrows/play/back/home/help | Slices in `Assets/Images/Spritesheets/mainmenu_sprite_sheet.png`, `settings_sprite_sheet.png`, `paused_sprite_sheet.png`, `gameplay_sprite_sheet.png`. `FloodUISkin.asset` keys include Play, Continue, Back, Home, Help, Restart. Arrow suitability is inferred from these authored icon roles; no new dedicated tutorial arrow was generated. |
| Cyan/selected frames | `Assets/Images/Spritesheets/levels_sprite_sheet.png`, `powerups_sprite_sheet.png`, `custom_mode_sprite_sheet.png`; existing `UIState` normal/selected/disabled sprites and per-state overrides. |
| Glow | `Assets/Images/Effects/cube_glow_512.png`, `Assets/Images/Effects/Win Glow.png`, glow slices in the popup/victory sheets. |
| Popup panels/buttons | `Assets/Images/Spritesheets/achievement_popup_sprite_sheet.png`, `currency_panel_sprite_sheet.png`, `currency_panel_center_spike.png`, `currency_panel_right_spike.png`, `mainmenu_sprite_sheet.png`, `paused_sprite_sheet.png`, `settings_sprite_sheet.png`. |
| Power icons | `Assets/Images/Spritesheets/powerups_sprite_sheet.png`; `Assets/Images/Icons/undo_icon_2048.png`; `auto_solver_cube_play_cyan_2048.png`, `auto_solver_wand_cyan_2048.png`; `Assets/Images/Icons/Ads Icon.png`. |
| Goal progress | `Assets/Images/Icons/diamond_filled_512.png`, `diamond_unfilled_512.png`; existing goal rows and level badges. |
| Other progress | Gameplay/level slider track/fill sprites, tier connector fill, star sprites in `level_complete_sprite_sheet.png` and existing achievement/level sprite sheets. |
| Font | `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset` is referenced by economy visuals; TMP components may have authored overrides. |
| World highlight | `Assets/FloodFill/Art/PowerUps/PowerUpOutline.mat` and `.shader`, used by `PowerUpHighlight`. |
| Rounded graphics | Existing `Assets/FloodFill/Art/UI/PanelBackgrounds/*.png` and authored panel sprite assets. |

Reference images under `Assets/Images/References` are design references, not automatically a complete usable runtime prefab. Existing imported sprites were inspected through metadata/references; visual quality of every slice and device appearance were not exercised in this audit.

### 13.3 What is supported versus needs extending

- **Button emphasis:** `UIState.Apply/ApplyState`, palette `Outline`, `TouchInput.PressFeedback`, attention animations. A tutorial must not permanently overwrite a control's own availability/sprite state.
- **Cube emphasis:** `PowerUpHighlight.Show` provides pulsing primary/secondary world highlights; camera focus helpers can reveal a target.
- **Dimming:** existing popup backdrop Images/CanvasGroups provide themed dimming. There is no reusable spotlight-hole/input-mask API for arbitrary controls/world cubes.
- **Input outside a target:** uGUI raycasts and `ICanvasRaycastFilter` are present, but `GoalDismissRaycast` only implements the goals dismissal tap behavior. It is not a tutorial whitelist for one button/cube while preserving camera gestures.
- **Anchored instructions:** the replenishment popup already computes source-button origin/reverse motion and Undo placement. `ReplenishmentPanel.UndoPose` and `EconomyUI` are useful examples; no general tutorial anchoring component exists.
- **Context text:** the power instruction TMP can show messages; sharing it with a tutorial without ownership rules risks power/hint cancellation erasing tutorial instructions.
- **Responsive layout:** `SafeArea` applies `Screen.safeArea` anchors (`UI/SafeArea.cs:13`); `UIFit` scales authored frames to fit. A future instruction anchor should recompute from live RectTransforms/world projection on viewport/safe-area changes, not cache screenshot coordinates.
- **Animation reuse:** DOTween panel fades, press feedback, star pops, confetti, laurel movement, reward sparkle flicker/spin, hero-glow animation, reward flights and source-button popup motion exist. A tutorial should wait for actual readiness/animation conditions, not reproduce fixed delays in a second animation system.

---

## 14. Pause, focus, locks and inactivity

There is **no shared last-meaningful-player-interaction tracker** or implemented inactivity-guidance service. Existing tap timestamps in camera code recognize double taps; notification timestamps debounce messages. They are not suitable universal idle clocks.

Current signals/state that a future coordinator can inspect:

| Situation | Current evidence / effect | Needed distinction for guidance |
|---|---|---|
| Thinking on the board | Playing state, HUD visible, no accepted action. | An idle threshold is a future design choice; elapsed time alone does not establish struggle. |
| Orbit/pan/zoom | Private gesture flags and changing camera save state; focus-interruption event. | Add user-input events or carefully sample while excluding automatic focus/framing. |
| Selecting paint | `SelectedColorIndex`, `UIChanged`, audio accepted-color signal; debounced save. | Count accepted/manual selection as activity without assuming a move happened. |
| Reading goals | `SecondaryGoalsUI.IsOpen`; Toggle does not pause gameplay. | Suspend idle prompting while reading. Timer may continue; do not infer inactivity from no move. |
| Power targeting/hint | `PowerUpController.State`, `SelectedKind`, `IsTargeting`, `IsExecuting`, `CurrentHint`; hint worker private. | A hint in progress or displayed should own assistance UI; avoid duplicate calculation. |
| Purchase/reward modal | `EconomyUI.IsOpen`; manager economy pause hold/revision. | Do not prompt behind or over the modal, and do not release another owner's pause. |
| Pause/settings/home confirmation | `IsGamePaused`, UI screen state, manager readiness gates. | Pause idle accumulation; closing should reset/rebase it. |
| Background/focus loss | `Application.isFocused`, `OnApplicationPause`, suspended timer and saves. | Exclude wall time in background; cancel/revalidate pending guidance on resume. |
| Board entry/outcome animation | `IsLoading`, `IsStartAnimationPlaying`, `VisualsSettledAt`, `IsResultReady`, `VictoryPopup.IsAnimating`. | Never overlay a target that is not yet selectable/stable. |
| Solver analysis/playback | Separate player budget check tasks, controller Calculating state, development/playback flags, solver input lock. | No single public all-solvers-busy flag; future shared ownership/scheduling is needed. |
| Undo | `GameManager.IsUndoing`, camera input temporarily disabled, pending restoration. | Do not advance a step from transient reverse visuals or request a hint on the old state. |

`PauseGame` sets `audioPaused`/pause revision and refreshes gates rather than globally setting timeScale to zero (`GameManager.cs:280`). `AcquireEconomyPause/ReleaseEconomyPause` are reference-counted and check prior pause/revision before resuming (`Economy/Runtime/GameManager.Economy.cs:12–19`). This is a useful ownership pattern for future tutorial pauses, but it is currently economy-specific.

Game elapsed time is not a generic wall-clock inactivity measure: its update requires `CanInteract` or the special executing-power branch. Player solver paint locking can make `CanInteract` false even while automatic playback continues. Guidance should use its own **meaningful interactive-time** clock and explicit exclusions, not compare only `ElapsedSeconds`.

**Proposed coordination rules:** one pending guidance request per attempt/revision; record manual interaction separately from automated actions; stop/rebase idle timing during all excluded states; cancel on board/step/screen change; validate again before display; use a cooldown after dismissal or action; and do not layer a second hint on an existing paid/free hint. There is no such complete coordinator currently.

---

## 15. Controlled tutorial-board feasibility

The board restoration and numbered-definition models already support explicit occupied integer coordinates and color indices. A controlled connected mask with a starting marker/captured component and supported bounding size can be represented by `VoxelBoardSaveData`; it need not be generated by the procedural shape algorithm. World geometry is reconstructed from the normal voxel prefab.

Validation primitives:

- `VoxelBoardManager.RestorePersistentState` / `CanRestoreUnfinishedState` / saved-state validation (`Board/VoxelBoardManager.cs:335–505`) check supported geometry data, coordinates/colors, required starting/captured state and appropriate unfinished conditions.
- `NumberedLevelDefinition.Snapshot` (`Goals/SecondaryGoalModels.cs:59`) produces the solver snapshot.
- `RegionGraph.TryBuild` and `SolverValidator.Validate` (`Solver/SolverValidator.cs:8–25`) check graph/connectivity/legal sequence and final uniform result.
- `SecondaryGoalGenerator.Trace` verifies a winning witness within budget and can check compatible goals.
- Solver optimality is optional; a validated known teaching route is often the relevant proof, with runtime live-move verification still required.

| Planned tutorial stage | Existing feasibility | What must be authored/verified later |
|---|---|---|
| Level 1: palette/region/merge/win/camera | Same move engine, explicit layout, region graph, camera framing and selection exist. | A connected controllable board, visible intended targets, teaching sequence and camera-action detection. Hide all power controls through an authoritative visibility policy. |
| Level 2: Color Swap useful connection | Direct single-cube edit supports bridging a gap/splitting a color component. | A bridge cube whose recolor actually creates the intended connection; free allowance/receipt and no-cost tutorial policy. |
| Level 3: Smart Hint and following it | Solver recommendations, palette/world highlights, camera focus, paid-hint-following bookkeeping exist. | A neutral free guidance context and a stable expected action; do not assume the first heuristic plan is the only valid teaching move. |
| Level 4: Color Blast | Center + up to six neighbors are explicit targets. | A suitable visible neighborhood and intended color; prove the blast's exact connectivity effect and a solvable continuation. |
| Level 5: normal move then Undo | Snapshot captures the normal move; camera-return/reverse visuals exist. | A nonterminal move with moves remaining, enough demonstration allowance and step policy for durable Undo completion. |
| Level 6: introduce optional solver | Budget-checked plan, confirmation and real playback exist. | A presentation at zero stock, future contextual struggle detection, optional activation/allowance semantics and explicit completion/reward policy. |

**Proposed integration without changing procedural generation:** introduce a definition provider/launch context at the existing load/restore boundary. It can supply authored validated board/goal/witness data to the same board, solver validation, manager and checkpoint pipeline. Keep normal procedural generation untouched for ordinary levels. The current `RestoreNumberedDefinition` helper is private and tied to numbered publication/scoring, so a clean public provider seam would be an extension, not something already exposed as a tutorial loader.

This audit does not create layouts, reserve identities, assign actual teaching goals, replace first-six definitions, or choose separate-versus-numbered tutorial storage. Existing-player definitions and restart compatibility must be considered before that decision.

---

## 16. Development and testing tools

### 16.1 Current tools

| Menu / feature | Source / current function |
|---|---|
| `Tools/Flood Fill/Auto Solver` | `Assets/Development/AutoSolver/Editor/AutoSolverWindow.cs:47`: analysis, validated playback, pause/resume/step/stop, restart/next, auto-next and auto-start continuation, speed and diagnostics. Checking auto-start does not itself start a run; a started solver session governs continuation. |
| `Tools/Flood Fill/Data/Solver Summary` | `Assets/Development/AutoSolver/Editor/AutoSolverSummaryWindow.cs:23`, `AutoSolverSummaryStore`/Recorder: attempts including unfinished/failing levels, tries, moves/allowance/required estimate, seed, difficulty, time and outcomes; grouped summaries. |
| `Tools/Flood Fill/Game Balance` | `Assets/FloodFill/Editor/Balance/GameBalanceWindow.cs:15`: edits balance configuration/validation. It is not a player-data reset. |
| `Tools/Flood Fill/Achievement Menu` | `Assets/FloodFill/Editor/Achievements/AchievementMenu.cs:24`: catalog editing/validation/import/export, read-only player inspection and separate isolated testing tools. |
| `Tools/Flood Fill/Economy Menu` | `Assets/FloodFill/Editor/Economy/EconomyMenu.cs:23`: configuration/reward templates/limits, explicit isolated profile testing/import and test-wallet deletion. |
| `Tools/Flood Fill/Data/Reset All` | `Assets/FloodFill/Editor/DataMenu.cs:15–54`: confirmed full **real Editor-install** data reset outside Play Mode; deletes persistent saves/backups/caches, PlayerPrefs and solver history, clears caches and requests script reload. It explicitly clears isolated-profile selection before the real reset. **Do not invoke for legitimate-player tutorial testing.** |
| `Tools/Flood Fill/Data/Reset Numbered Progress (With Backup)` | `Assets/FloodFill/Editor/CampaignSetup.cs:92`: narrower campaign reset/backup, preserving achievements and inventory. Still a real-profile operation, not an isolated tutorial test. |
| `Tools/Flood Fill/Create 3D Demo` | `Assets/FloodFill/Editor/DemoCreator.cs:43`: scene/content authoring. Do not regenerate the live edited scene merely to add onboarding. |
| `Tools/Flood Fill/Verify Solver Against Gameplay`, `Profile Move Solver` | `Editor/SolverGameplayVerification.cs:21`, `MoveSolverProfiler.cs:41`: solver/live-semantic verification and profiling. |
| UI/install/repair commands | `Editor/UIPrefabSetup.cs`, LevelSelectionSetup, SecondaryGoalsSetup, GoalDiamondsSetup, VictoryPopupSetup, GameplayAutoSolverSetup, DevelopmentToolsSetup, PauseNavigationSetup, ItemsComingSoonSetup, CustomItemsComingSoonSetup. These can write assets/scenes and were not run. |
| Power-up install/debug | `Editor/PowerUpSetup.cs`, `UndoSetup.cs`; `PowerUpController` inspector add/refill/clear/cancel/hint-preview/visual-preview/reload/reset buttons. Development operations can mark provenance/eligibility. |
| Audio tools | `Editor/AudioSetup.cs`, `AudioVerification.cs`, audio mixer/prefab authoring and inspector diagnostics. |
| UI previews / apply | `Editor/UIPrefabSetup.cs` custom MobileUI inspector: ordered screen previews, Custom Menu, achievement reward/notification previews and owning-prefab Apply Changes. These are authoring aids, not tutorial launchers. |
| Runtime Development Tools | Settings → Development Tools: important solver status/start/stop/restart/next, Show FPS, refill powers and Add Auto Solver. Treat its solve/stock provenance as development testing, not normal tutorial gameplay. |

### 16.2 Existing verification code and isolation

Project verification utilities are primarily Editor `BeginBatch`/static execution methods and custom assertions, not proof that a Unity Test Runner suite was just executed. Relevant current examples:

- `Assets/FloodFill/Editor/DataResetVerification.cs`: reset and fresh-install startup.
- `Editor/Campaign/CampaignVerification.cs`, `LevelSelectionVerification.cs`, `ContinueVerification.cs`, `SaveRecoveryVerification.cs`: unlocks, definitions, Continue and recovery.
- `Editor/PowerUpVerification.cs`, `UndoVerification.cs`, `GoalDiamondsVerification.cs`, `SecondaryGoalsVerification.cs`: live action/goal/Undo integration.
- `Editor/GameplayAutoSolverVerification.cs`, `StandaloneAutoSolverVerification.cs`, `AutoSolverBudgetVerification.cs`: player button/plan budget paths.
- `Assets/Development/AutoSolver/Editor/DevelopmentAchievementVerification.cs`, `AutoSolverWorkflowVerification.cs`, `AutoSolverCompletionVerification.cs`, `AutoSolverSummaryVerification.cs`: Editor adapter, development-vs-player policy, attempts and history.
- `Editor/Economy/RewardsSummaryVerification.cs`, `RewardEntryVerification.cs`, `EconomyVerification.cs`, `EconomyColdVerification.cs`, `ResultTimingVerification.cs`, `SolverResumeVerification.cs`, `AchievementScreenLifecycleVerification.cs`: transactions, UI, cold recovery, solver resumability and lifecycle.
- `Editor/Balance/GameBalanceVerification.cs`, `Achievements/AchievementVerification.cs`, camera/input/audio/UI verification files and player-script compilation helpers.

Some older utilities set a test company/product and delete preferences; newer economy/profile tests use `ProfilePaths.SetEditorTestRoot` and its dedicated directory. Do not assume every verification entry point is harmless in the production Editor. Audit its setup first, use a separate project copy and disposable preferences, and keep real player data untouched.

One source-confirmed test mismatch relevant to future onboarding tests: `Editor/Campaign/CampaignVerification.cs:138–139` expects the level grid visible for all three modes/pages. Current `LevelSelection` deliberately hides Items content/blocks page changes. That assertion is stale relative to Coming Soon behavior; it should not be used as evidence that a tutorial/board change broke gameplay without a baseline comparison. No test was run or fixed during this audit.

### 16.3 Future tutorial testing support

Current isolated profiles, snapshot/definition models, public numbered launch, solver validators and batch harness patterns can support future tests. Dedicated commands for starting an arbitrary **tutorial step**, resetting **only tutorial progress**, simulating tutorial allowance exhaustion or forcing an inactivity step do not exist.

A future harness should seed a disposable profile with explicit tutorial state; enter through the same router/loader; simulate actions through real controls/manager APIs; interrupt between journal/session/step commits; restart with that same isolated profile; and assert exact board/step/allowance consistency and no duplicate claims. Test pause, background, camera use, a cancelled/stale hint, rapid actions, zero stock, full stock, loss, Undo and tutorial version migration. Keep deterministic injected clocks for inactivity tests separate from genuine wall time. These are recommendations only.

---

## 17. Integration risks and recommended modular boundaries

### 17.1 Reuse classification

**Reuse as core functionality:** board snapshots/restoration and voxel prefab; same-color region move logic; region graph/simulator/solution validation; camera framing/focus primitives; skin/sprites/fonts/feedback; logical timer and checkpoint data; inventory/economy journal and claim IDs; progression/best-record machinery; authored controls and safe-area/frame layout.

**Minor-to-moderate extensions:** typed accepted/rejected action events; per-level-ready/outcome-ready events; manual gesture activity events; authoritative tutorial control visibility; neutral hint presentation; scoped modal/notification ownership; generic live control/world-target instruction anchoring.

**Substantial integration work:** profile migration/startup routing, versioned tutorial content and step state, atomic board/step/allowance persistence across all paid/Undo/solver actions, tutorial-specific eligibility and bounded demonstration policy, interruption recovery and a coherent inactivity coordinator. None requires a duplicate board or move engine.

### 17.2 Confirmed limitations and source-level risks

| Finding | Evidence / impact | Recommended future handling |
|---|---|---|
| Startup always shows Main Menu; no tutorial fields | `MobileUI.BuildUI`, `SessionSaveData`. | One synchronized router after profile readiness, with pre-initialization provenance capture/migration. |
| First-six ordinary levels are seeded random-color shells, not lessons | LevelRules, seed formula, numbered publication. | Evaluate controlled definitions versus ordinary identities; do not overwrite existing players' definitions. |
| HUD coverage differs from win component | `GameManager.CapturedPercentage` vs `VoxelBoardManager.IsFullyCaptured`. | Teach the actual merge/uniform-board objective; do not infer terminal success from fill alone. This is a semantic mismatch for onboarding, not an observed new runtime failure. |
| Hint alternatives can lack verified/budget-fitting finish | `HintService.Calculate`, `RevealHint`. | Label confidence honestly; only call a finish guaranteed when a validated fitting continuation exists. |
| Free preview changes achievement eligibility in development | `CalculateHintPreview`, `BeginHint(true)`. | Add a neutral guidance purpose; do not reuse development contamination as tutorial policy. |
| External disable flags are rewritten | PowerUpBar/UndoButton/AutoSolver availability refresh. | Combine tutorial restrictions inside an authoritative availability/visibility policy. |
| No general manual input/invalid-action receipt | Early returns/private camera gestures. | Add post-commit/read-only semantic events with action source and stable IDs. |
| Single Undo and terminal-state restrictions | `CanUndoLastMove`, single `undoMove`. | Author a safe nonterminal teaching action; explicitly model step handling after Undo. |
| Tutorial checkpoint consistency absent | No tutorial payload in session/journal/Undo. | Extend the existing transaction payload and recovery reducers before allowing paid demonstrations. |
| Ordinary session overwrite is not atomic | Temp + `File.Copy`; primary-only TryLoad. | Evaluate atomic replacement/backup recovery as separate future persistence work; test forced interruption. |
| Transient paid hint/targeting UI is not resumed | Controller state is not in SessionSaveData. | Recreate neutral tutorial presentation without charging again; resume from committed logical state. |
| New-level load can precede a usable session checkpoint | Session deletion/generation/publication sequence. | Persist launch intent/step transition before the vulnerable phase and reconcile on startup. |
| Replay recalculates allowance under current balance | `RestoreNumberedDefinition`, line 55. | Freeze/version tutorial teaching assumptions and define migration policy. |
| Time/optional goals can oppose teaching pauses/routes | Timer gates, goal types and random witness-based goals. | Explicit timer/goal policy for instructional reading and demonstrations. |
| Normal tutorial actions would affect achievements/rewards | Existing manager reducers/checkpoints. | Source-aware action/attempt policy including recovery, not merely UI suppression. |
| Paid/player solver semantics are intentionally restrictive | Sticky `autoSolverUsed`, one-star/reward policy. | Separate optional player-assistance use from a bounded tutorial demonstration context. |
| Zero solver stock plus hidden button and no live ads | Config/UI/ad placeholders. | Explicit non-purchasing introduction/allowance decision; no assumed stock or ad grant. |
| Notification ownership has no tutorial guard | `AchievementNotifications.Update`, immediate content messages. | Defer queues using scoped ownership; coordinate pointer consumption and priorities. |
| Victory labels differ from actual reward ledger | `VictoryPopup.cs:52` vs EconomyRules. | Use economy-calculated feedback if tutorial teaches rewards; preserve single payout authority. |
| Repeated searches/writes can cost mobile time | Separate solver gates, bounded tasks, full JSON snapshots, per-action sync I/O. | One guidance request at a time, cancellation/revision validation, debounced instruction-only updates, measure on device. No measured performance claim is made here. |

### 17.3 Proposed modular architecture, not an implementation

A future design can separate responsibilities as follows:

1. **Startup/profile router:** distinguishes existing installs, valid tutorial resume and new starts only after normal services are ready; preserves corrupted-profile recovery.
2. **Versioned tutorial definitions:** stable level/step IDs, explicit target predicates and presentation requirements, introduced-control masks and teaching board references. Avoid hardcoded hierarchy/pixel assumptions.
3. **Tutorial coordinator:** state machine driven by manager post-commit receipts and actual readiness; owns only tutorial sequencing, not board rules/scoring/inventory logic.
4. **Gameplay adapter/provider seam:** starts/restores a controlled definition through the existing manager/board pipeline and exposes precise action outcomes; never recolors a duplicate tutorial board independently.
5. **Source-aware policy/allowances:** explicit manual, tutorial demonstration, free advisory guidance, development testing and player Auto Solver contexts; enforces bounded temporary usage and outcome/achievement/economy rules at transaction and recovery boundaries.
6. **Guidance presenter/input policy:** themed anchored instructions, hand/highlight, safe-area placement and contextual input whitelist; scoped ownership with pause, goals, notifications, hints and normal UI.
7. **Inactivity coordinator:** recognizes meaningful manual activity, excludes noninteractive time, coalesces neutral hint requests and cancels stale results.
8. **Persistence extension:** tutorial payload and allowance/action receipts inside the existing session/journal, with install-wide completion/migration metadata reconciled rather than stored in a competing gameplay-save system.
9. **Isolated test harness:** exercises each step and crash boundary using the same gameplay adapter and disposable profiles.

Whether the first six normal numbered identities should be the teaching identities remains open. This architecture describes the seams needed to evaluate both options without duplicating gameplay or changing procedural generation during the audit.

---

## 18. Information not verified and runtime checks still required

The following were **not** verified by execution during this audit:

- A clean application launch, real scene lifecycle ordering on a device, current rendered layout, touch responsiveness or camera gesture feel.
- Exact generated initial color maps, start components, reference solution lengths, allowances and goal targets for fresh levels `0_0_1` through `0_0_6`.
- Contents or compatibility of any particular player's existing definitions/session/achievement/wallet files. Existing immutable definitions may differ from the fresh schedule table.
- Actual Smart Hint latency, peak memory, CPU/GC, task cancellation delay or viewport-visibility success on representative mobile devices.
- Real OS kill/focus/background behavior, filesystem failure timing, and recovery under interrupted session overwrite, paid hint display, Undo, solver activation or level transition.
- Device-specific safe areas, rotated aspect ratios, final nested-prefab/scene-override presentation and all imported sprite slices' visual quality.
- A signed Android/iOS binary, installed target device behavior, store provisioning or a functioning advertisement callback. No current rewarded-ad implementation was found in source.
- Runtime deserialization defaults for every legacy definition asset missing newly added economy override fields; no explicit serialized guaranteed solver rewards were found. Audit those resolved definitions before relying on a hidden reward route.
- Any future tutorial action, board, step, allowance, routing policy, guide overlay or tutorial save migration: none exists as a completed implementation in the inspected source.

**Verification discipline:** this report was produced through read-only C#/Unity YAML/package/build-setting inspection, source cross-references and arithmetic on serialized schedules/seeds. Existing verification utilities and historical reports were identified, but their presence is not presented as a test run for this audit. No reset command, save writer, asset setup/repair command or Unity runtime/build was invoked.

Only this requested Markdown document was created. All proposed changes remain recommendations.

---

## Final integration matrix

| System | Current implementation | Reusable functionality | Required tutorial extension | Risk |
|---|---|---|---|---|
| Startup/profile | One scene; MobileUI opens Main Menu; services can create profile data during initialization. | ManagerReady, IsBuilt, profile stores and Continue validation. | Profile migration/provenance and synchronized new/resume/menu router. | High: misclassifying existing or damaged profiles. |
| Level progression | 1,200 numbered slots, sequential/category gates, immutable generated definitions. | Identity, seeds, unlock rules, initial board snapshots. | Define tutorial identity/version/provider and migration policy. | High: existing first-six definitions and completion/reward coupling. |
| Controlled boards | Explicit coordinate/color snapshots and validated witnesses supported. | RestorePersistentState, RegionGraph, SolverValidator, Trace. | Authored lesson definitions and loader seam; no duplicate engine. | Medium: visible/selectable target and teaching-route proof. |
| Normal moves | Free-region recolor, immediate logical edit, post-action scoring/checkpoints. | SelectColor, normal click path, component merge logic. | Typed accepted/rejected/post-commit events with provenance. | Medium: early event ordering and zero-progress moves. |
| Camera/input | Mouse/touch orbit/pan/zoom, separate gates, hint focus and UI raycasts. | Framing, state capture, focus/visibility and highlights. | Manual gesture events and scoped target/action restrictions. | Medium: confusing auto focus with player activity or blocking gestures. |
| Smart Hint calculation | Async cached/validated plans plus legal alternatives; bounded searches. | HintService.Calculate/LegalFallback and result metadata. | Shared request coordination, remaining-budget confidence and stale-result policy. | Medium: expensive overlap and overclaiming solvability. |
| Hint presentation | World/palette highlights, camera focus, paid use at usable display. | Highlight/focus/instruction primitives. | Neutral free presentation purpose without developer marking or usage/payment. | High: stock/statistic/eligibility contamination. |
| Swap/Blast | Transactional direct edits, target/color flow, default zero move cost. | Existing targeting, recolor, visuals and rollback. | Persisted per-demonstration allowance and source-aware action receipt. | High: permanent stock consumption or repeat grants. |
| Undo | One saved prior action; camera return/reverse effect; retained paid use. | Undo snapshot, journaled restore, lifecycle completion. | Tutorial step/allowance semantics and durable-vs-visual completion event. | High: step mismatch, expecting multi-Undo or refunded fees/time. |
| Player Auto Solver | Stock-gated fitting plan, confirmation, paid activation, restricted completion and resumable plan. | Actual normal-move playback and pending activation recovery. | Optional contextual suggestion, zero-stock introduction, explicit demo policy. | High: assisted restrictions or accidental activation/refund exploit. |
| Development solvers | Full performance progression simulation with development monetary provenance. | Editor adapter, playback controls, summary and isolated verification patterns. | Dedicated tutorial test context/launch commands. | Medium: confusing testing policy with real onboarding. |
| Economy/inventory | Shared durable store, revisions, purchase offers, one-time reward receipts and batch claims. | Journal/transactions, deterministic reward snapshots, capacity protection. | Tutorial allowance data in the same commit; explicit payout eligibility. | High: double rewards, farmable allowances or false ad receipts. |
| Achievements | Catalog/action/outcome/time reducers with receipt recovery and assistance filtering. | Existing semantic probes, progression metrics and durability. | Explicit tutorial event/attempt source through reducers and recovery. | High: unintended skill/power-use achievements or lost legitimate credit. |
| Optional goals | Up to three bounded witness-demonstrated goals saved per level. | Definitions, tracker, UI diamonds and reward deduplication. | Controlled/omitted compatible teaching goals and timer policy. | Medium: instructions conflict with color/time/efficiency constraints. |
| Session/Continue | Logical board, timing, score, goals, one Undo, camera and assistance checkpointed. | Existing schema, validation, pending-session recovery and restore path. | Versioned tutorial payload, atomic step/action/allowance reconciliation and launch intent. | High: split-brain step vs board; interrupted ordinary overwrite. |
| UI/theme | Authored Canvas/screens, state sprites, TMP, world outlines, hand sprite, safe area and tweens. | Existing art/controls/feedback/anchoring examples. | Tutorial presenter, spotlight/input filter and responsive target anchoring. | Medium: hierarchy/layout ownership and repeated refresh overrides. |
| Pause/inactivity | Pause flags, economy holds, focus handling and many readiness predicates. | State inspection, pause ownership pattern and cancellation points. | Meaningful-interaction clock, exclusion policy and single guidance owner. | Medium: prompting during reading/background/animations. |
| Notifications/popups | Bounded queue, victory deferral, dismiss-on-press; manual achievement claims. | Queue and close APIs, modal pause holds. | Scoped tutorial deferral/priority and pointer-consumption coordination. | Medium: covering a lesson target or erasing queued feedback. |
| Testing/reset | Editor reset menus, isolated profile routing, many batch verification utilities. | Disposable profiles and real gameplay verification entry points. | Tutorial-specific seed/step/reset/restart/interruption/inactivity fixtures. | High if real-player reset tools are used; manageable with enforced isolation. |
