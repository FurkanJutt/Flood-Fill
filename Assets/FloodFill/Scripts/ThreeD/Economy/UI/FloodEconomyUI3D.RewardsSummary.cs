using System;
using FloodFill.ThreeD.Audio;
using UnityEngine;
namespace FloodFill.ThreeD.Economy
{
    public sealed partial class FloodEconomyUI3D
    {
        public FloodAchievementRewardsSummary3D rewardsSummary;
        private string[] summaryRewardIds=Array.Empty<string>();
        private bool IsRewardsSummaryOpen=>rewardsSummary!=null&&rewardsSummary.gameObject.activeSelf;
        private void InitializeRewardsSummary()
        {
            if(rewardsSummary==null)rewardsSummary=GetComponentInChildren<FloodAchievementRewardsSummary3D>(true);
            if(rewardsSummary==null)return;
            rewardsSummary.claimAll.onClick.AddListener(ClaimAllRewards);rewardsSummary.close.onClick.AddListener(DismissRewardsSummary);
            FloodAudioManager.Instance?.BindControl(rewardsSummary.claimAll,"Claim All Rewards",false);
            FloodAudioManager.Instance?.BindControl(rewardsSummary.close,"Close Rewards",false);
            rewardsSummary.gameObject.SetActive(false);
        }
        private void OpenRewardsSummary()
        {
            if(stopping||submitting||rewardsSummary==null||owner==null||!owner.EconomySafeForRewards||replenishment.activeSelf)return;
            rewardPopup.SetActive(false);rewardId=null;rewardsSummary.feedback.text="";
            RefreshRewardsSummary();Present(rewardsSummary.gameObject,rewardsSummary.panel);
        }
        private void RefreshRewardsSummary()
        {
            try{var totals=FloodEconomyService3D.PendingRewardTotals(out summaryRewardIds);rewardsSummary.Bind(totals,visuals);}
            catch(Exception e){summaryRewardIds=Array.Empty<string>();rewardsSummary.claimAll.interactable=false;rewardsSummary.feedback.text=e.Message;}
        }
        private void ClaimAllRewards()
        {
            if(submitting||!IsRewardsSummaryOpen||summaryRewardIds.Length==0)return;
            var ids=(string[])summaryRewardIds.Clone();var flight=FloodRewardFlight3D.Capture(rewardsSummary.cards);
            submitting=true;rewardsSummary.claimAll.interactable=false;
            if(FloodEconomyService3D.ClaimAll(ids,out var error))
            {CloseRewardsSummary(true);submitting=false;FloodAudioSignals.Popup(false);FloodRewardFlight3D.Play(owner,flight);}
            else{RefreshRewardsSummary();rewardsSummary.feedback.text=error??"Rewards could not be saved.";submitting=false;}
        }
        private void CloseRewardsSummary(bool resume)
        {
            if(!IsRewardsSummaryOpen)return;
            rewardsSummary.gameObject.SetActive(false);summaryRewardIds=Array.Empty<string>();ReleasePause(resume);
        }
        private void DismissRewardsSummary(){if(!IsRewardsSummaryOpen)return;CloseRewardsSummary(true);FloodAudioSignals.Popup(false);}
    }
}
