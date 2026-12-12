using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Economy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FloodFill.EditorTools
{
    public static class UIPrefabSetup
    {
        public const string Folder = "Assets/FloodFill/Prefabs/UI";
        public const string CanvasPath = Folder + "/FloodFillCanvas.prefab";
        private const string DemoPath = "Assets/FloodFill/Scenes/FloodFill3DDemo.unity";

        [MenuItem("Tools/Flood Fill/UI/Install Editable UI in Demo Scene")]
        public static void InstallInDemo()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before installing UI prefabs.");
            // Only this scene's Canvas/controller are migrated; board, camera, materials and audio stay authored.
            var scene = SceneManager.GetSceneByPath(DemoPath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(DemoPath, OpenSceneMode.Additive);
            var manager = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<GameManager>(true)).Single();
            var canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true)).First(value => value.isRootCanvas);
            InstallInScene(scene, manager, canvas, manager.BoardManager.VoxelPrefab);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        public static MobileUI InstallInScene(Scene scene, GameManager manager, Canvas oldCanvas, VoxelCell voxel)
        {
            var current = oldCanvas.GetComponent<MobileUI>();
            if (current != null && PrefabUtility.IsPartOfPrefabInstance(current)) return current;
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPath);
            if (prefab == null)
            {
                var temporary = new GameObject("FloodFillCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                SceneManager.MoveGameObjectToScene(temporary, scene);
                EditorUtility.CopySerialized(oldCanvas, temporary.GetComponent<Canvas>());
                EditorUtility.CopySerialized(oldCanvas.GetComponent<CanvasScaler>(), temporary.GetComponent<CanvasScaler>());
                temporary.layer = 5;
                var ui = temporary.AddComponent<MobileUI>();
                var previous = manager.GetComponent<MobileUI>();
                if (previous != null) EditorUtility.CopySerialized(previous, ui);
                ui.Initialize(manager, temporary.transform, voxel);
                ui.BuildEditableLayoutForEditor();
                foreach (GameObject screen in ui.EditorScreens)
                    PrefabUtility.SaveAsPrefabAssetAndConnect(screen, Folder + "/" + screen.name + ".prefab", InteractionMode.AutomatedAction);
                prefab = PrefabUtility.SaveAsPrefabAsset(temporary, CanvasPath);
                UnityEngine.Object.DestroyImmediate(temporary);
                if (prefab == null) throw new InvalidOperationException("UI prefab save failed.");
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var controller = instance.GetComponent<MobileUI>();
            controller.Initialize(manager, instance.transform, voxel);
            EditorUtility.SetDirty(controller);
            PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
            var legacy = manager.GetComponent<MobileUI>();
            if (legacy != null) UnityEngine.Object.DestroyImmediate(legacy);
            UnityEngine.Object.DestroyImmediate(oldCanvas.gameObject);
            Selection.activeGameObject = instance;
            return controller;
        }
    }

    [CustomEditor(typeof(MobileUI))]
    public sealed class MobileUIAuthoringInspector : UnityEditor.Editor
    {
        private bool refreshApplyState=true,canApplyChanges;
        private void OnEnable()
        {
            AutoSolverInventory.Changed+=OnAutoSolverStockChanged;
            Undo.postprocessModifications+=OnModified;Undo.undoRedoPerformed+=InvalidateApplyState;
            EditorApplication.projectChanged+=InvalidateApplyState;PrefabUtility.prefabInstanceUpdated+=OnPrefabUpdated;
        }
        private void OnDisable()
        {
            AutoSolverInventory.Changed-=OnAutoSolverStockChanged;
            Undo.postprocessModifications-=OnModified;Undo.undoRedoPerformed-=InvalidateApplyState;
            EditorApplication.projectChanged-=InvalidateApplyState;PrefabUtility.prefabInstanceUpdated-=OnPrefabUpdated;
        }
        private void OnAutoSolverStockChanged()=>Repaint();
        private UndoPropertyModification[] OnModified(UndoPropertyModification[] changes){InvalidateApplyState();return changes;}
        private void OnPrefabUpdated(GameObject root)
        {
            var ui=target as MobileUI;
            if(ui!=null&&root!=null&&(root.transform.IsChildOf(ui.transform)||ui.transform.IsChildOf(root.transform)))InvalidateApplyState();
        }
        private void InvalidateApplyState(){refreshApplyState=true;Repaint();}
        public override void OnInspectorGUI()
        {
            var ui = (MobileUI)target;
            if(refreshApplyState&&!Application.isPlaying){canApplyChanges=UILayoutApply.HasChanges(ui);refreshApplyState=false;}
            using(new EditorGUI.DisabledScope(Application.isPlaying||!canApplyChanges))
            {
                if(GUILayout.Button("Apply Changes"))
                {
                    UILayoutApply.Apply(ui);InvalidateApplyState();
                }
            }
            EditorGUILayout.HelpBox("Apply Changes saves edited layout properties to each object's owning prefab, including nested screens. Screen-preview visibility is excluded.",MessageType.Info);

            EditorGUILayout.HelpBox("Edit the screen prefabs or RectTransforms directly. Screen previews follow the canvas Hierarchy order and work outside Play Mode. The notification preview also works in Play Mode.", MessageType.Info);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                foreach (GameObject screen in ui.EditorScreens)
                    if (screen != null && GUILayout.Button("Preview " + ui.EditorPreviewLabel(screen)))
                    {
                        foreach (GameObject item in ui.EditorScreens)
                        {
                            Undo.RecordObject(item, "Preview UI Screen");
                            item.SetActive(item == screen);
                            EditorUtility.SetDirty(item);
                        }
                        var overlay=ui.GetComponentInChildren<EconomyUI>(true);
                        if(overlay!=null&&overlay.rewardPopup!=null)
                        {
                            Undo.RecordObject(overlay.rewardPopup,"Preview UI Screen");overlay.rewardPopup.SetActive(false);
                        }
                        ui.GetComponentInChildren<FloodFill.CloudSave.CloudSaveUI>(true)?.Close();
                        ui.GetComponentInChildren<FloodFill.RemoteServices.Announcements.AnnouncementsUI>(true)?.CloseForNavigation();
                        ui.GetComponentInChildren<FloodFill.RemoteServices.RewardInboxUI>(true)?.CloseForNavigation();
                        SceneView.RepaintAll();
                    }
                var economy=ui.GetComponentInChildren<EconomyUI>(true);
                var rewardPreview=economy!=null&&economy.rewardPopup!=null?economy.rewardPopup.GetComponent<AchievementRewardPopup>():null;
                using(new EditorGUI.DisabledScope(rewardPreview==null))
                {
                    if(GUILayout.Button("Preview Achievement Reward Popup"))
                    {
                        foreach(var screen in ui.EditorScreens)
                        {
                            Undo.RecordObject(screen,"Preview Achievement Reward Popup");
                            screen.SetActive(screen.GetComponent<AchievementScreen>()!=null);
                        }
                        ui.GetComponentInChildren<FloodFill.RemoteServices.Announcements.AnnouncementsUI>(true)?.CloseForNavigation();
                        ui.GetComponentInChildren<FloodFill.RemoteServices.RewardInboxUI>(true)?.CloseForNavigation();
                        Undo.RegisterFullObjectHierarchyUndo(economy.gameObject,"Preview Achievement Reward Popup");
                        economy.gameObject.SetActive(true);economy.transform.SetAsLastSibling();
                        economy.replenishment.SetActive(false);economy.rewardPopup.SetActive(true);
                        economy.rewardPanel.localScale=Vector3.one;
                        rewardPreview.Preview(economy);
                        EditorUtility.SetDirty(economy.rewardPopup);SceneView.RepaintAll();
                    }
                }
            }
            EditorGUILayout.Space(8);
            var cloud=ui.GetComponentInChildren<FloodFill.CloudSave.CloudSaveUI>(true);
            using(new EditorGUI.DisabledScope(cloud==null))
            {
                if(GUILayout.Button("Preview Cloud Save Panel"))ui.PreviewCloudSavePanel();
                if(GUILayout.Button("Preview Restore Progress Popup"))ui.PreviewCloudRestorePopup();
                if(GUILayout.Button("Preview Save Conflict Popup"))ui.PreviewCloudConflictPopup();
                if(GUILayout.Button("Preview Cloud Save Confirmation Popup"))ui.PreviewCloudConfirmationPopup();
            }
            EditorGUILayout.Space(8);
            if(GUILayout.Button("Preview Update Available Popup"))ui.PreviewUpdateAvailablePopup();
            if(GUILayout.Button("Preview Update Ready Popup"))ui.PreviewUpdateReadyPopup();
            EditorGUILayout.Space(8);
            using(new EditorGUI.DisabledScope(ui.GetComponentInChildren<FloodFill.RemoteServices.RewardInboxUI>(true)==null))
            {
                if(GUILayout.Button("Preview Reward Inbox"))ui.PreviewRewardInbox();
                if(GUILayout.Button("Preview Remote Reward Claim Popup"))ui.PreviewRemoteRewardClaimPopup();
                if(GUILayout.Button("Preview Remote Reward Result Popup"))ui.PreviewRemoteRewardResultPopup();
            }
            EditorGUILayout.Space(8);
            using(new EditorGUI.DisabledScope(ui.GetComponentInChildren<FloodFill.RemoteServices.Announcements.AnnouncementsUI>(true)==null))
            {
                if(GUILayout.Button("Preview Announcements Screen"))ui.PreviewAnnouncementsScreen();
                if(GUILayout.Button("Preview Announcement Popup (Cycle Types)"))ui.PreviewAnnouncementPopup();
                if(GUILayout.Button("Preview Announcement History Reset Popup"))ui.PreviewAnnouncementResetPopup();
            }
            EditorGUILayout.Space(16);
            var notification = ui.GetComponentInChildren<AchievementNotifications>(true);
            using (new EditorGUI.DisabledScope(notification == null || notification.panel == null))
            {
                if (GUILayout.Button("Preview Achievement Notification"))
                {
                    if (Application.isPlaying) notification.Preview();
                    else
                    {
                        var panel = notification.panel;
                        Undo.RecordObjects(new UnityEngine.Object[] { panel, panel.gameObject }, "Preview Achievement Notification");
                        bool visible = !panel.gameObject.activeSelf;
                        panel.alpha = 1f;
                        panel.blocksRaycasts = false;
                        panel.interactable = false;
                        panel.gameObject.SetActive(visible);
                        EditorUtility.SetDirty(panel);
                        EditorUtility.SetDirty(panel.gameObject);
                        SceneView.RepaintAll();
                    }
                }
            }
            var messagingNotification = ui.GetComponentInChildren<FloodFill.RemoteServices.Messaging.MessagingNotificationView>(true);
            using(new EditorGUI.DisabledScope(messagingNotification == null || messagingNotification.panel == null))
            {
                if(GUILayout.Button(new GUIContent("Preview Messaging Notification", "In Play Mode, queues the preview until the Main Menu is unobstructed.")))
                {
                    if(Application.isPlaying)ui.PreviewMessagingNotification();
                    else
                    {
                        var panel=messagingNotification.panel;
                        Undo.RecordObjects(new UnityEngine.Object[]{panel,panel.gameObject,messagingNotification.title,messagingNotification.body},"Preview Messaging Notification");
                        bool visible=!panel.gameObject.activeSelf;
                        messagingNotification.title.text="FLOOD FILL";
                        messagingNotification.body.text="This is a notification preview. No game data or rewards are changed.";
                        panel.alpha=1f;panel.blocksRaycasts=false;panel.interactable=false;panel.gameObject.SetActive(visible);
                        EditorUtility.SetDirty(panel);EditorUtility.SetDirty(panel.gameObject);
                        EditorUtility.SetDirty(messagingNotification.title);EditorUtility.SetDirty(messagingNotification.body);
                        SceneView.RepaintAll();
                    }
                }
            }
            EditorGUILayout.Space(12);
            using(new EditorGUI.DisabledScope(true))EditorGUILayout.IntField("Auto Solver Count",ui.AutoSolverCount);
            var ads=FloodFill.ThreeD.Advertisements.AdvertisementService.Instance;
            using(new EditorGUI.DisabledScope(!Application.IsPlaying(ui.gameObject)||ads==null||!ads.DeveloperTestingAllowed||ads.FullScreenActive))
                if(GUILayout.Button("Reset solver ads cooldown"))ui.ResetSolverAdsCooldown();
            DrawDefaultInspector();
        }
    }
}
