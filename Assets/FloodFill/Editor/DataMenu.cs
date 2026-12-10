using System;
using System.IO;
using FloodFill.Development.AutoSolver;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEngine;

namespace FloodFill.EditorTools
{
    public static class DataMenu
    {
        private const string ResetMenu = "Tools/Flood Fill/Data/Reset All";

        [MenuItem(ResetMenu)]
        public static void ResetAll()
        {
            if (!CanReset()) return;
            if (!EditorUtility.DisplayDialog("Reset all game data?",
                    "Clear all progression, achievements, rewards, currency, inventory, settings, Continue data, generated level caches, backups, and solver history for this Editor install? This cannot be undone. Google Play cloud backups are preserved and can be offered for restore on Android.",
                    "Reset All", "Cancel")) return;
            try
            {
                ProfilePaths.SetEditorTestRoot("");
                ResetActiveProfile();
                Debug.Log("Flood Fill data reset. The next Play session will start with fresh-install defaults.");
                EditorUtility.RequestScriptReload();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Reset could not finish", exception.Message, "OK");
            }
        }

        [MenuItem(ResetMenu, true)]
        private static bool CanReset() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        // The menu selects the real install; isolated verification selects its own profile.
        internal static void ResetActiveProfile()
        {
            if (!CanReset()) throw new InvalidOperationException("Stop Play Mode before resetting game data.");
            // Closing the solver first lets its final writes finish before deleting its history.
            foreach (var window in Resources.FindObjectsOfTypeAll<AutoSolverWindow>()) window.Close();
            string directory = Path.GetFullPath(ProfilePaths.DevicePath);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
            Directory.CreateDirectory(directory);
            FloodFill.CloudSave.CloudProfileStorage.ForgetRoutingAfterLocalReset();
            AutoSolverSummaryStore.ResetSharedHistory();
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            SessionPersistence.ClearNumberedDefinitionCache();
            PowerUpInventory.ResetCacheForVerification();
            // Do not recreate a catalog before startup captures new-install evidence.
            LevelProgression.ClearProfileCache();
            // Keep an explicit intent even if an inspector reads defaults before Play.
            FloodFill.ThreeD.Tutorial.TutorialStartup.RequestFreshOnboarding();
            SceneView.RepaintAll();
        }
    }
}
