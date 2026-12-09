using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        public bool PowerUpGameplayVisible=>hud!=null&&hud.activeInHierarchy;
        public GameObject PowerUpHud=>hud;
        private TMP_Text powerInstruction;
        private string normalPowerInstruction;
        private Transform powerInstructionHand;
        private bool initialInstructionDismissed,hasPowerInstruction;
        private float powerInstructionExpiresAt;
        private bool powerInstructionInUse;
        private Outline[] powerPaletteOutlines;
        private int powerPaletteHint=-1;
        private void EnsurePowerUpUI()
        {
            if(powerInstruction==null&&hud!=null)
                foreach(var text in hud.GetComponentsInChildren<TMP_Text>(true))if(text.text.Contains("Choose a color")){powerInstruction=text;normalPowerInstruction=text.text;break;}
            if(powerInstructionHand==null&&hud!=null)
                foreach(var item in hud.GetComponentsInChildren<Transform>(true))if(item.name=="TouchHint"){powerInstructionHand=item;break;}
            if(powerPaletteOutlines==null&&colorButtons.Count>0)
            {
                powerPaletteOutlines=new Outline[colorButtons.Count];
                for(int i=0;i<colorButtons.Count;i++)
                {
                    var outline=colorButtons[i].GetComponent<Outline>();if(outline==null)outline=colorButtons[i].gameObject.AddComponent<Outline>();
                    outline.effectDistance=new Vector2(4,-4);outline.effectColor=Color.cyan;outline.enabled=false;powerPaletteOutlines[i]=outline;
                }
            }
        }
        public void ReflowPowerUpInstruction(RectTransform bar)
        {EnsurePowerUpUI();if(powerInstruction!=null)powerInstruction.rectTransform.anchoredPosition=new Vector2(20,bar.anchoredPosition.y+bar.rect.height*.5f+50);}
        public void SetPowerUpInstruction(string text)
        {
            EnsurePowerUpUI();hasPowerInstruction=!string.IsNullOrEmpty(text);
            powerInstructionExpiresAt=Time.unscaledTime+2f;powerInstructionInUse=false;
            if(powerInstruction!=null)powerInstruction.text=text;RefreshPowerUpInstructionVisibility();
        }
        public void RestorePowerUpInstruction()
        {
            EnsurePowerUpUI();if(hasPowerInstruction)initialInstructionDismissed=true;
            hasPowerInstruction=false;powerInstructionInUse=false;
            if(powerInstruction!=null)powerInstruction.text=normalPowerInstruction;RefreshPowerUpInstructionVisibility();
        }
        private void UpdatePowerUpInstructionLifetime()
        {
            if(!hasPowerInstruction)return;
            var power=manager!=null?manager.PowerUps:null;
            if(power!=null&&power.State!=PowerUps.PowerUpState.Idle){powerInstructionInUse=true;return;}
            if(powerInstructionInUse||Time.unscaledTime>=powerInstructionExpiresAt)RestorePowerUpInstruction();
        }
        private void RefreshPowerUpInstructionVisibility()
        {
            EnsurePowerUpUI();
            // Continued attempts have already introduced color selection. Keep the
            // generic hint dismissed across pause/resume and subsequent levels.
            if(manager!=null&&manager.MoveCount>0)initialInstructionDismissed=true;
            bool visible=hasPowerInstruction||!initialInstructionDismissed;
            if(powerInstruction!=null)powerInstruction.gameObject.SetActive(visible);
            if(powerInstructionHand!=null)powerInstructionHand.gameObject.SetActive(visible);
        }
        private void SelectGameplayColor(int color)
        {
            bool targeting=manager.PowerUps!=null&&manager.PowerUps.IsTargeting;
            bool accepted=manager.CanChooseColor&&!Goals.SecondaryGoalsUI.ConsumedPointerThisFrame&&
                Tutorial.TutorialPolicy.AllowColor(color)&&color>=0&&color<manager.PowerUpColorCount&&
                (targeting?manager.PowerUps.PaletteAllowed(color):color!=manager.SelectedColorIndex);
            manager.SelectColor(color);
            if(!accepted)return;
            initialInstructionDismissed=true;
            if(!targeting)hasPowerInstruction=false;
            RefreshPowerUpInstructionVisibility();
        }
        public void SetPowerUpPaletteHint(int color)
        {
            EnsurePowerUpUI();powerPaletteHint=color;if(powerPaletteOutlines==null)return;
            for(int i=0;i<powerPaletteOutlines.Length;i++)if(powerPaletteOutlines[i]!=null)powerPaletteOutlines[i].enabled=i==color;
        }
        public void SetMergePaletteSelection(int source,int destination)
        {
            EnsurePowerUpUI();powerPaletteHint=-1;
            for(int i=0;i<powerPaletteOutlines.Length;i++)
            {
                powerPaletteOutlines[i].enabled=i==source||i==destination;
                powerPaletteOutlines[i].effectColor=i==source?Color.white:Color.cyan;
            }
        }
        public void PulsePowerUpPalette(float speed)
        {
            if(powerPaletteHint<0||powerPaletteOutlines==null||powerPaletteHint>=powerPaletteOutlines.Length||powerPaletteOutlines[powerPaletteHint]==null)return;
            var tint=new Color(.4f,1,1,.65f+.35f*Mathf.Sin(Time.unscaledTime*speed*Mathf.PI));powerPaletteOutlines[powerPaletteHint].effectColor=tint;
        }
        private void RefreshPowerUpPaletteAvailability()
        {
            if(manager==null||manager.PowerUps==null||!manager.PowerUps.IsTargeting)return;
            for(int i=0;i<colorButtons.Count;i++)colorButtons[i].interactable=manager.CanInteract&&manager.PowerUps.PaletteAllowed(i)&&i!=manager.PowerUps.TargetColor;
        }
    }
}
