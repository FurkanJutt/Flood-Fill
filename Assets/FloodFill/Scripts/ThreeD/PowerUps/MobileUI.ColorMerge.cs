using FloodFill.ThreeD.PowerUps;
using TMPro;
using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        [SerializeField] private GameObject colorMergeConfirmation;
        [SerializeField] private TMP_Text colorMergeQuestion;
        private bool colorMergePauseHeld;
        public bool ColorMergeConfirmationHoldingPause=>colorMergePauseHeld;
        public void OpenColorMergeConfirmation(int source,int destination)
        {
            if(colorMergeConfirmation==null||colorMergeQuestion==null)
            {manager.PowerUps.CancelActivePowerUp();SetPowerUpInstruction("Color Merge confirmation is not configured.");return;}
            string ColorLabel(int color)=>"<color=#"+ColorUtility.ToHtmlStringRGB(manager.BoardManager.PaletteColor(color))+">"+PowerUpController.ColorName(color)+"</color>";
            colorMergeQuestion.text="Merge all "+ColorLabel(source)+" blocks into "+ColorLabel(destination)+"?";
            if(!colorMergePauseHeld){colorMergePauseHeld=true;manager.AcquireEconomyPause();}
            colorMergeConfirmation.SetActive(true);colorMergeConfirmation.transform.SetAsLastSibling();
        }
        public void CloseColorMergeConfirmation(bool resume=true)
        {
            if(colorMergeConfirmation!=null)colorMergeConfirmation.SetActive(false);
            if(!colorMergePauseHeld)return;colorMergePauseHeld=false;
            if(manager!=null)manager.ReleaseEconomyPause(resume);
        }
    }
}
