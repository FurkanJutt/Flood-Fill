# Saving authored UI layouts

Select **FloodFillCanvas** and use **Apply Changes** in its FloodFillMobileUI3D Inspector. The button is enabled outside Play Mode when unapplied authored layout overrides exist. It ignores screen-preview visibility and automatic content-frame fitting.

Layout properties are saved to their defining prefab. For example, a button inside GameplayHUD is saved into GameplayHUD; a button defined inside the nested PowerUpBar is saved into PowerUpBar. Placement of a nested prefab's root is stored in its containing prefab, so the PowerUpBar's placement within GameplayHUD stays in GameplayHUD. The tool also finds overrides already saved on FloodFillCanvas and pushes them to the appropriate child prefabs. Fresh scene edits take priority over older Canvas-level values.

The tool applies serialized property overrides for existing prefab objects. Unity's standard Overrides workflow remains available for adding/removing objects or components. A Layout Group still controls its children's layout when enabled; edit that group's settings or disable it for manual child placement. When editing a prefab directly in Prefab Mode, Unity's Save/Auto Save handles its own directly authored properties; Apply Changes handles nested prefab overrides.

Runtime no longer repositions the Undo button or rewrites the power-up row's dimensions, placement, spacing or child layout widths from settings. These values now come from the saved RectTransforms and layout components. Button feedback and screen activation also preserve authored scale. Live inventory, availability, sprites and quantities still update normally. The Undo Position helper remains an explicit authoring/setup operation.

Preview buttons still follow the canvas hierarchy. Notification preview remains separated at the end and available in Play Mode.

Verification uses isolated prefab fixtures and a separate player profile. Repeated widgets keep per-instance placement overrides in their containing prefab; the tool does not overwrite all level tiles with one shared instance layout. Derived positions controlled by Layout Groups are excluded.

It covers direct scene edits, changes previously saved only to the outer Canvas, deeper nesting, nested-root placement, priority of fresh edits, clean/dirty button state, and preservation of the power-up row/Undo/quantity placement across runtime refreshes. No production UI positions are automatically migrated; press Apply Changes to save your edits to their owning prefabs.

Validation: 22 focused nested-prefab and runtime layout checks passed, including authored button scale after feedback. In a separate copy of the current project Canvas, 386 existing layout overrides were routed to nested prefabs while all 862 RectTransforms retained their positions and sizes; Apply was disabled after saving. The production prefab layouts were left intact for you to apply through the new button.
