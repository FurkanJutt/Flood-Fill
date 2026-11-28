# Undo power-up control

The HUD has a separate square Undo button immediately to the right of the three power-up buttons. It uses `undo_icon_2048.png` and the existing square navy pagination-button sprite. It is outside the power-up row's layout group; narrow layouts reserve room for it. Undo is the fourth power-up type, with a visible quantity and one charge consumed per successful use. Its enabled state, starting quantity, maximum stock, unlimited development mode and sound use FloodPowerUpSettings3D. Defaults are 3 starting charges and a maximum of 99.

Undo restores the most recent successful normal recolor, Color Swap or Color Blast while the level is still in progress. It returns that action's move cost and restores its board colors, connected/cumulative capture flags, score, selected color and secondary-goal attempt. Paid power-up and Hint inventory stays consumed; Undo also consumes its own charge. Elapsed time is not refunded. One pending move is retained; an invalid action does not replace it, and a completed Undo cannot be pressed repeatedly.

Before reversal the camera interpolates to the view saved at the move. Color/pop animation phases then run backward, with the wave moving from the outer changed cells toward its source. Board cells are updated in place, avoiding a board rebuild. Normal interaction and repeated Undo presses are blocked until reversal finishes.

The Undo checkpoint is additive to existing version-1 sessions, with an explicit availability flag for Unity serialization. Continue restores it; old saves without Undo remain loadable. The restored checkpoint and Undo charge are committed through the existing inventory write-ahead transaction before animation starts. A failed inventory write leaves the charge and move unchanged. App pause, focus loss, navigation or restart safely completes an active reversal so a transient camera/board state cannot overwrite the saved result.

Legacy three-slot inventories migrate by appending Undo once, preserving all previous quantities, revision and pending transaction data. Legacy three-slot usage arrays are extended without resetting their counters. Add Undo and Use Undo buttons are available on FloodPowerUps3D; refill/clear commands and the Development Tools refill include Undo.

Global achievement receipts and unique capture credit remain monotonic. Actual historical action statistics and already-earned achievements are not rolled back or awarded again. Current attempt state returns to the prior board move, preserving actual paid power-up/Hint use and eligibility restrictions. Undo marks the attempt assisted for achievements that prohibit power-ups, while tracking Undo separately from Swap, Hint and Blast. Existing achievements that require the original three types still require Swap, Hint and Blast. RNG state and score-credit state are restored for replay consistency.

Runtime: `Assets/FloodFill/Scripts/ThreeD/PowerUps/FloodFillGameManager3D.Undo.cs` and `FloodUndoButton3D.cs`. Authored button: `Assets/FloodFill/Prefabs/UI/GameplayHUD.prefab`. Editor repair: **Tools → Flood Fill → Power-Ups → Install Undo Button**.

Validation uses isolated Unity profiles, real normal and paid moves, camera changes, Continue, repeated presses and a simulated app pause. Physical device testing remains outstanding.

Verification: 44 Unity assertions passed. Android and iOS production scripts compiled (70 assemblies each). A rendered phone-width HUD confirmed the button sits separately to the right of the power-ups. Tests used an isolated profile; no production saves were reset.

Power-up inventory correction: 60 Unity assertions passed, including old inventory migration, visible quantity binding, one-charge consumption, zero-stock blocking, failed-save rollback, Add Undo, Use Undo, refill/clear, Continue and inventory reload.

Final power-up correction validation: 228 achievement assertions passed (including four-slot usage migration and original three-type requirements); 60 Undo integration checks passed; Android/iOS scripts compiled successfully.
