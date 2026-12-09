#if UNITY_EDITOR
using System;
using System.Linq;
using System.Text.RegularExpressions;
using FloodFill.ThreeD.Audio;
using TMPro;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        public string EditorPreviewLabel(GameObject screen) => screen == setup ? "Custom Menu" : screen == results ? "Out of Moves" : screen.name;

        public GameObject[] EditorScreens => new[] { developmentTools, achievementScreen != null ? achievementScreen.gameObject : null, menu, setup, howTo, settings, hud, pause, results, loading, homeConfirmation, victoryPopup != null ? victoryPopup.gameObject : null, levelSelection != null ? levelSelection.gameObject : null }.Where(screen => screen != null).OrderBy(screen => screen.transform.GetSiblingIndex()).ToArray();

        /// <summary>Explicit one-time editor construction. Runtime only uses the saved references.</summary>
        public void BuildEditableLayoutForEditor()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Generate UI outside Play Mode.");
            if (safeRoot != null) throw new InvalidOperationException("This Canvas already has an authored UI. Edit its prefabs directly.");
            if (canvasRoot == null) canvasRoot = transform;
            uiSkin = Resources.Load<UISkin>("FloodUISkin");
            safeRoot = MakeRect("SafeArea", canvasRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).transform;
            Stretch((RectTransform)safeRoot);
            safeRoot.gameObject.AddComponent<SafeArea>();
            BuildScreens();
            BuildFpsCounter();
            fpsLabel.transform.parent.gameObject.SetActive(false);
            ConfigurePersistentActions();
            ConfigureStateVisuals();
            UpdateModeSections();
            masterAudioSlider.SetValueWithoutNotify(1f);
            musicAudioSlider.SetValueWithoutNotify(.65f);
            sfxAudioSlider.SetValueWithoutNotify(.8f);
            masterAudioValue.text = "100%"; musicAudioValue.text = "65%"; sfxAudioValue.text = "80%";
            progress.fillAmount = 0f;
            foreach (Transform item in GetComponentsInChildren<Transform>(true)) item.gameObject.layer = 5;
            foreach (GameObject screen in EditorScreens)
            {
                int childCount = screen.transform.childCount;
                var content = MakeRect("Content", screen.transform, new Vector2(.5f,.5f), new Vector2(.5f,.5f), Vector2.zero, new Vector2(1080,1920));
                for (int i = 0; i < childCount; i++) screen.transform.GetChild(0).SetParent(content.transform, false);
                content.AddComponent<UIFit>();
            }
            // Give labels meaningful names for Hierarchy editing, without using names for bindings.
            foreach (TMP_Text label in GetComponentsInChildren<TMP_Text>(true))
            {
                string title = Regex.Replace(label.text, "<.*?>", string.Empty).Split('\n')[0];
                label.name = title.Length == 0 ? "DynamicText" : title.Substring(0, Math.Min(40, title.Length));
            }
            HideAll(); menu.SetActive(true);
            manager = null; // The prefab resolves its scene game manager at runtime.
            Canvas.ForceUpdateCanvases();
        }

        private void ConfigurePersistentActions()
        {
            foreach (Button button in GetComponentsInChildren<Button>(true))
            {
                var binding = button.gameObject.AddComponent<UIActionBinding>();
                string label = button.name.EndsWith("Button") ? button.name.Substring(0, button.name.Length - 6) : button.name;
                binding.audioLabel = label;
                if (modeButtons.Contains(button)) { binding.action = UIAction.Mode; binding.index = modeButtons.IndexOf(button); }
                else if (sizeButtons.Contains(button)) { binding.action = UIAction.Size; binding.index = sizeButtons.IndexOf(button); }
                else if (difficultyButtons.Contains(button)) { binding.action = UIAction.Difficulty; binding.index = difficultyButtons.IndexOf(button); }
                else if (colorButtons.Contains(button)) { binding.action = UIAction.Color; binding.index = colorButtons.IndexOf(button); }
                else if (button == fruitDropdownButton) binding.action = UIAction.FruitDropdown;
                else if (button.transform.IsChildOf(fruitDropdownMenu.transform)) { binding.action = UIAction.Fruit; binding.index = Array.IndexOf(FruitNames, label); }
                else
                {
                    switch (label)
                    {
                        case "PLAY": binding.action = UIAction.Play; break;
                        case "CONTINUE": binding.action = UIAction.Continue; break;
                        case "CUSTOM": binding.action = UIAction.Setup; break;
                        case "HOW TO PLAY": binding.action = UIAction.Help; break;
                        case "SETTINGS": binding.action = UIAction.Settings; break;
                        case "QUIT": binding.action = UIAction.Quit; break;
                        case "START GAME": binding.action = UIAction.StartGame; break;
                        case "HOME": binding.action = UIAction.Home; break;
                        case "PAUSE": binding.action = UIAction.Pause; break;
                        case "CONFIRM": binding.action = UIAction.ConfirmHome; break;
                        case "RESUME": binding.action = UIAction.Resume; break;
                        case "RESTART": case "TRY AGAIN": binding.action = UIAction.Restart; break;
                        case "MAIN MENU": binding.action = button.transform.IsChildOf(pause.transform) ? UIAction.Home : UIAction.ReturnToMenu; break;
                        case "PLAY AGAIN": binding.action = UIAction.Result; break;
                        case "BACK": binding.action = button.transform.IsChildOf(homeConfirmation.transform) ? UIAction.CancelHome : button.transform.IsChildOf(settings.transform) ? UIAction.SettingsBack : button.transform.IsChildOf(loading.transform) ? UIAction.ReturnToMenu : UIAction.Menu; break;
                        default: throw new InvalidOperationException("Unmapped UI control: " + label);
                    }
                }
                button.onClick.RemoveAllListeners();
                UnityEventTools.AddPersistentListener(button.onClick, binding.Invoke);
            }
            BindEditorSlider(masterAudioSlider, UIAction.MasterVolume, "MASTER VOLUME");
            BindEditorSlider(musicAudioSlider, UIAction.MusicVolume, "MUSIC VOLUME");
            BindEditorSlider(sfxAudioSlider, UIAction.SfxVolume, "SOUND EFFECTS");
            BindEditorToggle(showCurrentBlockToggle, UIAction.ShowCurrentBlock, "SHOW CURRENT BLOCK");
            BindEditorToggle(musicAudioToggle, UIAction.MusicEnabled, "MUSIC ENABLED");
            BindEditorToggle(sfxAudioToggle, UIAction.SfxEnabled, "SOUND EFFECTS ENABLED");
            var feedback = sfxAudioToggle.gameObject.AddComponent<AudioUIOverride>();
            feedback.silent = true; // SFX mute emits its own shared toggle feedback through Master.
        }

        private void BindEditorSlider(Slider slider, UIAction action, string label)
        {
            var binding = slider.gameObject.AddComponent<UIActionBinding>();
            binding.action = action; binding.audioLabel = label;
            slider.onValueChanged.RemoveAllListeners();
            UnityEventTools.AddPersistentListener(slider.onValueChanged, binding.SetValue);
        }

        private void BindEditorToggle(Toggle toggle, UIAction action, string label)
        {
            var binding = toggle.gameObject.AddComponent<UIActionBinding>();
            binding.action = action; binding.audioLabel = label;
            toggle.onValueChanged.RemoveAllListeners();
            UnityEventTools.AddPersistentListener(toggle.onValueChanged, binding.SetEnabled);
        }

        private void ConfigureStateVisuals()
        {
            Transform icon = resultActionLabel.transform.parent.Find("Icon");
            if (icon != null)
            {
                var state = icon.gameObject.AddComponent<UIState>();
                state.normalSprite = uiSkin.Find("Restart"); state.selectedSprite = uiSkin.Find("Play");
                state.Apply(false);
            }
            foreach (var buttons in new[] { modeButtons, sizeButtons, difficultyButtons })
                for (int i = 0; i < buttons.Count; i++)
                {
                    Button button = buttons[i];
                    var state = button.gameObject.AddComponent<UIState>();
                    state.normalSprite = uiSkin.Find(buttons == sizeButtons ? "Tile" : "Secondary");
                    state.selectedSprite = uiSkin.Find(buttons == sizeButtons ? "SelectedTile" : "Primary");
                    state.Apply(i == (buttons == difficultyButtons ? 1 : 0));
                }
            foreach (Toggle toggle in new[] { showCurrentBlockToggle, musicAudioToggle, sfxAudioToggle })
            {
                var state = toggle.gameObject.AddComponent<UIState>();
                state.normalSprite = uiSkin.Find("SwitchOff"); state.selectedSprite = uiSkin.Find("SwitchOn");
                Image image = (Image)toggle.targetGraphic;
                image.type = Image.Type.Simple; image.preserveAspect = true;
                image.rectTransform.sizeDelta = new Vector2(104,57);
                if (toggle.graphic != null) toggle.graphic.gameObject.SetActive(false);
                toggle.graphic = null;
                state.Apply(toggle.isOn);
            }
        }
    }
}
#endif
