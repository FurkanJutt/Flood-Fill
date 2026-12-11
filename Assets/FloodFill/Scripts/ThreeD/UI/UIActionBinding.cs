using UnityEngine;
using UnityEngine.UI;

namespace FloodFill.ThreeD
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodFillUIAction")]

    public enum UIAction
    {
        Play, Continue, Setup, Help, Settings, Quit, StartGame, Menu, Pause,
        Resume, Restart, ReturnToMenu, Result, FruitDropdown, Mode, Size,
        Difficulty, Fruit, Color, MasterVolume, MusicVolume, SfxVolume,
        MusicEnabled, SfxEnabled, ShowCurrentBlock, Levels,
        Home, ConfirmHome, CancelHome, SettingsBack,
        PromptSavedLevelRestart, ConfirmSavedLevelRestart, CancelSavedLevelRestart, Achievements,
        PromptAutoSolver, ConfirmAutoSolver, CancelAutoSolver, ConfirmColorMerge, CancelColorMerge,
        PrivacyOptions, WatchSolverAdvertisement, ReloadAdvertisements, ResetAdvertisementCounters, ResetSolverAdvertisementProgress, ResetInterstitialCounter, ResetConsentForTesting, TestRewardedAdvertisement, TestInterstitialAdvertisement, ConfirmSolverAdvertisement, CancelSolverAdvertisement, AcknowledgeSolverAdvertisement, ResetSolverAdsCooldown, ConfirmPauseRestart, CancelPauseRestart, CameraOptions, DevelopmentTools, WatchMoreMovesAdvertisement, CloudSave, CloudDiagnostics, SoundSettings, AccountSettings
    }

    /// <summary>Persistent prefab event target. References survive renaming and reparenting.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodFillUIAction3D")]
    public sealed class UIActionBinding : MonoBehaviour
    {
        public UIAction action;
        public int index;
        public string audioLabel;
        public void Invoke()
        {
            if (!Application.isPlaying) return;
            var owner = GetComponentInParent<MobileUI>();
            if (owner == null) return;
            owner.ExecuteAuthoredAction(action, index);
            TouchInput.PressFeedback(transform);
        }
        public void SetValue(float value)
        {
            if (Application.isPlaying) GetComponentInParent<MobileUI>()?.ExecuteAuthoredValue(action, value);
        }
        public void SetEnabled(bool value)
        {
            if (Application.isPlaying) GetComponentInParent<MobileUI>()?.ExecuteAuthoredToggle(action, value, GetComponent<Toggle>());
        }
    }
}
