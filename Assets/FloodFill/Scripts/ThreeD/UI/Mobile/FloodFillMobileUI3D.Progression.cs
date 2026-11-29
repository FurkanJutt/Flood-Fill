using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class FloodFillMobileUI3D
    {
        private static int CampaignMode(int customMode)=>customMode==0?1:customMode==1?0:2;
        private void OpenCustomSetup()
        {
            if(!FloodLevelProgression3D.CustomUnlocked)
            {FloodLevelProgression3D.Notify(FloodLevelProgression3D.CustomLockMessage(0,0,6));return;}
            NormalizeCustomSelection();RefreshChoices();Show(setup);
        }
        private void NormalizeCustomSelection()
        {
            if(modeIndex!=2&&!FloodLevelProgression3D.CustomModeUnlocked(CampaignMode(modeIndex)))
                modeIndex=FloodLevelProgression3D.CustomModeUnlocked(0)?1:0;
            if(modeIndex==2)return;
            while(difficultyIndex>0&&!FloodLevelProgression3D.CustomDifficultyUnlocked(CampaignMode(modeIndex),difficultyIndex))difficultyIndex--;
            if(sizeIndex<0||sizeIndex>=sizes.Length||!FloodLevelProgression3D.Rules.CustomSizeAllowed(difficultyIndex,sizes[sizeIndex]))sizeIndex=0;
        }
        private void RefreshProgressionUI()
        {
            if(setup!=null&&setup.activeSelf){NormalizeCustomSelection();RefreshChoices();}
            RefreshCustomLocks();
        }
        private void RefreshCustomLocks()
        {
            foreach(var binding in menu.GetComponentsInChildren<FloodFillUIAction3D>(true))
                if(binding.action==FloodFillUIAction.Setup)binding.GetComponent<FloodContentLockState3D>()?.SetLocked(!FloodLevelProgression3D.CustomUnlocked);
            for(int i=0;i<modeButtons.Count;i++)modeButtons[i].GetComponent<FloodContentLockState3D>()?.SetLocked(i!=2&&!FloodLevelProgression3D.CustomModeUnlocked(CampaignMode(i)));
            for(int i=0;i<difficultyButtons.Count;i++)difficultyButtons[i].GetComponent<FloodContentLockState3D>()?.SetLocked(!FloodLevelProgression3D.CustomDifficultyUnlocked(CampaignMode(modeIndex),i));
            for(int i=0;i<sizeButtons.Count;i++)sizeButtons[i].GetComponent<FloodContentLockState3D>()?.SetLocked(!FloodLevelProgression3D.Rules.CustomSizeAllowed(difficultyIndex,sizes[i]));
        }
    }
}
