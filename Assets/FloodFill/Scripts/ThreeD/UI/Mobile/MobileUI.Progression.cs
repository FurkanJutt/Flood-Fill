using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        private static int CampaignMode(int customMode)=>customMode==0?1:customMode==1?0:2;
        private void OpenCustomSetup()
        {
            if(!LevelProgression.CustomUnlocked)
            {LevelProgression.Notify(LevelProgression.CustomLockMessage(0,0,6));return;}
            NormalizeCustomSelection();RefreshChoices();Show(setup);
        }
        private void NormalizeCustomSelection()
        {
            if(modeIndex!=2&&!LevelProgression.CustomModeUnlocked(CampaignMode(modeIndex)))
                modeIndex=LevelProgression.CustomModeUnlocked(0)?1:0;
            if(modeIndex==2)return;
            while(difficultyIndex>0&&!LevelProgression.CustomDifficultyUnlocked(CampaignMode(modeIndex),difficultyIndex))difficultyIndex--;
            if(sizeIndex<0||sizeIndex>=sizes.Length||!LevelProgression.Rules.CustomSizeAllowed(difficultyIndex,sizes[sizeIndex]))sizeIndex=0;
        }
        private void RefreshProgressionUI()
        {
            if(setup!=null&&setup.activeSelf){NormalizeCustomSelection();RefreshChoices();}
            RefreshCustomLocks();
        }
        private void RefreshCustomLocks()
        {
            foreach(var binding in menu.GetComponentsInChildren<UIActionBinding>(true))
                if(binding.action==UIAction.Setup)binding.GetComponent<ContentLockState>()?.SetLocked(!LevelProgression.CustomUnlocked);
            for(int i=0;i<modeButtons.Count;i++)modeButtons[i].GetComponent<ContentLockState>()?.SetLocked(i!=2&&!LevelProgression.CustomModeUnlocked(CampaignMode(i)));
            for(int i=0;i<difficultyButtons.Count;i++)difficultyButtons[i].GetComponent<ContentLockState>()?.SetLocked(!LevelProgression.CustomDifficultyUnlocked(CampaignMode(modeIndex),i));
            for(int i=0;i<sizeButtons.Count;i++)sizeButtons[i].GetComponent<ContentLockState>()?.SetLocked(!LevelProgression.Rules.CustomSizeAllowed(difficultyIndex,sizes[i]));
        }
    }
}
