using FloodFill.ThreeD.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        private void BindAuthoredControls()
        {
            var audio = AudioManager.Instance;
            if (audio != null && audioSettingsOwner != audio)
            {
                UnbindAudioControls();
                audioSettingsOwner = audio;
                audio.SettingsChanged += RefreshAudioControls;
                foreach (var binding in GetComponentsInChildren<UIActionBinding>(true))
                {
                    var control = binding.GetComponent<Selectable>();
                    if (control != null) audio.BindControl(control, binding.audioLabel, binding.action == UIAction.SfxEnabled || binding.action == UIAction.Color);
                }
                RefreshAudioControls();
            }
            foreach (var binding in GetComponentsInChildren<UIActionBinding>(true))
                if (binding.action == UIAction.Quit)
                    binding.gameObject.SetActive(Application.platform != RuntimePlatform.Android && Application.platform != RuntimePlatform.IPhonePlayer);
        }

        public void ExecuteAuthoredAction(UIAction action, int index)
        {
            if (!built) return;
            switch (action)
            {
                case UIAction.Achievements: OpenAchievements(); break;
                case UIAction.Levels: OpenLevelSelection(); break;
                case UIAction.PromptAutoSolver: OpenAutoSolverConfirmation(); break;
                case UIAction.ConfirmAutoSolver: ConfirmAutoSolver(); break;
                case UIAction.CancelAutoSolver: CancelAutoSolver(); break;
                case UIAction.Play: PlayConfiguredGame(); break;
                case UIAction.Continue: Continue(); break;
                case UIAction.Setup: OpenCustomSetup(); break;
                case UIAction.Help: Show(howTo); break;
                case UIAction.Settings: OpenSettings(); break;
                case UIAction.Quit: Application.Quit(); break;
                case UIAction.StartGame: StartGame(); break;
                case UIAction.Menu: Show(menu); break;
                case UIAction.Pause: OpenPause(); break;
                case UIAction.Home: OpenHomeConfirmation(); break;
                case UIAction.ConfirmHome: ConfirmHome(); break;
                case UIAction.CancelHome: CancelHome(); break;
                case UIAction.SettingsBack: CloseSettings(); break;
                case UIAction.Resume: Resume(); break;
                case UIAction.Restart: Restart(); break;
                case UIAction.PromptSavedLevelRestart: PromptSavedLevelRestart(); break;
                case UIAction.ConfirmSavedLevelRestart: ConfirmSavedLevelRestart(); break;
                case UIAction.CancelSavedLevelRestart: CancelSavedLevelRestart(); break;
                case UIAction.ReturnToMenu: BackToMenu(); break;
                case UIAction.Result: OnResultAction(); break;
                case UIAction.FruitDropdown: ToggleFruitDropdown(); break;
                case UIAction.Mode: SetMode(index); break;
                case UIAction.Size: SetSize(index); break;
                case UIAction.Difficulty: SetDifficulty(index); break;
                case UIAction.Fruit: SetFruit(index); break;
                case UIAction.Color: manager.SelectColor(index); break;
            }
        }

        public void ExecuteAuthoredValue(UIAction action, float value)
        {
            var audio = AudioManager.Instance;
            if (audio == null) return;
            switch (action)
            {
                case UIAction.MasterVolume: audio.SetMasterVolume(value); break;
                case UIAction.MusicVolume: audio.SetMusicVolume(value); break;
                case UIAction.SfxVolume: audio.SetSfxVolume(value); break;
            }
        }

        public void ExecuteAuthoredToggle(UIAction action, bool value, Toggle control)
        {
            switch (action)
            {
                case UIAction.ShowCurrentBlock: SetShowCurrentBlock(value); break;
                case UIAction.MusicEnabled: AudioManager.Instance?.SetMusicEnabled(value); break;
                case UIAction.SfxEnabled: AudioManager.Instance?.SetSfxEnabledFromUI(value); break;
            }
            if (control != null) SkinSwitch(control);
        }
    }
}
