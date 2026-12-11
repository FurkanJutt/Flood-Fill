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
                    // Resume plays one dedicated cue at the press, before panel closing.
                    if (control != null) audio.BindControl(control, binding.audioLabel, binding.action == UIAction.SfxEnabled || binding.action == UIAction.Color || binding.action == UIAction.Resume);
                }
                RefreshAudioControls();
            }
            foreach (var binding in GetComponentsInChildren<UIActionBinding>(true))
                if (binding.action == UIAction.Quit)
                    binding.gameObject.SetActive(true);
        }

        public void ExecuteAuthoredAction(UIAction action, int index)
        {
            if (!built) return;
            if(Advertisements.AdvertisementService.Instance?.FullScreenActive==true)return;
            if(manager.IsResultReady&&(action==UIAction.Result||action==UIAction.Restart||action==UIAction.Levels||action==UIAction.ReturnToMenu||action==UIAction.Menu))
                if(Advertisements.AdvertisementService.Instance?.BeforeResultTransition(this,()=>ExecuteAuthoredAction(action,index))==true)return;
            Tutorial.TutorialPolicy.Activity();
            if(Tutorial.TutorialPolicy.Active&&Tutorial.TutorialPolicy.Owner.State.context==Tutorial.TutorialContext.Onboarding)
                if(action==UIAction.Menu||action==UIAction.Home||action==UIAction.ConfirmHome||action==UIAction.Levels||action==UIAction.ReturnToMenu||action==UIAction.Setup||action==UIAction.Help||action==UIAction.Achievements||action==UIAction.Play)return;
            if(action==UIAction.Result&&Tutorial.TutorialPolicy.Owner!=null&&Tutorial.TutorialPolicy.Owner.ResultAction())return;
            if(action==UIAction.PromptAutoSolver&&Tutorial.TutorialPolicy.Active&&AutoSolverCount==0)
            {Tutorial.TutorialPolicy.Owner.presenter.Show("Auto Solver needs stock from eligible rewards. Two completed rewarded ads from the Main Menu provide one Auto Solver. You can finish this lesson yourself.",false,null,Tutorial.TutorialPolicy.Practice);return;}
            switch (action)
            {
                case UIAction.WatchMoreMovesAdvertisement: WatchMoreMovesAdvertisement(); break;
                case UIAction.CloudSave: OpenCloudSave(); break;
                case UIAction.CloudDiagnostics: OpenCloudDiagnostics(); break;
                case UIAction.PrivacyOptions: OpenPrivacyOptions(); break;
                case UIAction.AccountSettings: settings.GetComponent<SettingsPanel>()?.OpenAccount(); break;
                case UIAction.SoundSettings: settings.GetComponent<SettingsPanel>()?.OpenSound(); break;
                case UIAction.CameraOptions: settings.GetComponent<SettingsPanel>()?.OpenCamera(); break;
                case UIAction.DevelopmentTools: OpenDevelopmentTools(); break;
                case UIAction.ResetSolverAdsCooldown: ResetSolverAdsCooldown(); break;
                case UIAction.AcknowledgeSolverAdvertisement: AcknowledgeSolverAdvertisement(); break;
                case UIAction.ConfirmSolverAdvertisement: ConfirmSolverAdvertisement(); break;
                case UIAction.CancelSolverAdvertisement: CancelSolverAdvertisement(); break;
                case UIAction.WatchSolverAdvertisement: WatchSolverAdvertisement(); break;
                case UIAction.ReloadAdvertisements: ReloadAdvertisements(); break;
                case UIAction.ResetAdvertisementCounters: ResetAdvertisementCounters(); break;
                case UIAction.ResetSolverAdvertisementProgress: ResetSolverAdvertisementProgress(); break;
                case UIAction.ResetInterstitialCounter: ResetInterstitialCounter(); break;
                case UIAction.ResetConsentForTesting: ResetConsentForTesting(); break;
                case UIAction.TestRewardedAdvertisement: Advertisements.AdvertisementService.Instance?.DeveloperShowRewarded(index,this); break;
                case UIAction.TestInterstitialAdvertisement: Advertisements.AdvertisementService.Instance?.DeveloperTestInterstitial(this); break;
                case UIAction.ConfirmColorMerge: manager.PowerUps.ConfirmMerge(); break;
                case UIAction.CancelColorMerge: manager.PowerUps.CancelActivePowerUp(); break;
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
                case UIAction.Quit: OpenQuitConfirmation(); break;
                case UIAction.StartGame: StartGame(); break;
                case UIAction.Menu: if(howTo!=null&&howTo.activeInHierarchy)CloseHowToPlay();else Show(menu); break;
                case UIAction.Pause: OpenPause(); break;
                case UIAction.Home: OpenHomeConfirmation(); break;
                case UIAction.ConfirmHome: ConfirmHome(); break;
                case UIAction.CancelHome: CancelHome(); break;
                case UIAction.SettingsBack: CloseSettings(); break;
                case UIAction.Resume: Resume(); break;
                case UIAction.Restart: Restart(); break;
                case UIAction.ConfirmPauseRestart: ConfirmPauseRestart(); break;
                case UIAction.CancelPauseRestart: CancelPauseRestart(); break;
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
                case UIAction.Color: SelectGameplayColor(index); break;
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
