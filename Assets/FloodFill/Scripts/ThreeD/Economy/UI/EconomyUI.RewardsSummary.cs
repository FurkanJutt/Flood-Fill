using System;
using FloodFill.ThreeD.Audio;
using UnityEngine;
namespace FloodFill.ThreeD.Economy
{
    public sealed partial class EconomyUI
    {
        public AchievementRewardsSummary rewardsSummary;
        private string[] summaryRewardIds=Array.Empty<string>();
        private bool IsRewardsSummaryOpen=>rewardsSummary!=null&&rewardsSummary.gameObject.activeSelf;
        private void InitializeRewardsSummary()
        {
            if(rewardsSummary==null)rewardsSummary=GetComponentInChildren<AchievementRewardsSummary>(true);
            if(rewardsSummary==null)return;
            rewardsSummary.claimAll.onClick.AddListener(ClaimAllRewards);rewardsSummary.close.onClick.AddListener(DismissRewardsSummary);
            AudioManager.Instance?.BindControl(rewardsSummary.claimAll,"Claim All Rewards",false);
            AudioManager.Instance?.BindControl(rewardsSummary.close,"Close Rewards",false);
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
            try{var totals=EconomyService.PendingRewardTotals(out summaryRewardIds);rewardsSummary.Bind(totals,visuals);}
            catch(Exception e){summaryRewardIds=Array.Empty<string>();rewardsSummary.claimAll.interactable=false;rewardsSummary.feedback.text=e.Message;}
        }
        private void ClaimAllRewards()
        {
            if(submitting||!IsRewardsSummaryOpen||summaryRewardIds.Length==0)return;
            var ids=(string[])summaryRewardIds.Clone();var flight=RewardFlight.Capture(rewardsSummary.cards);
            submitting=true;rewardsSummary.claimAll.interactable=false;
            if(EconomyService.ClaimAll(ids,out var error))
            {CloseRewardsSummary(true);submitting=false;AudioSignals.Popup(false);RewardFlight.Play(owner,flight);}
            else{RefreshRewardsSummary();rewardsSummary.feedback.text=error??"Rewards could not be saved.";submitting=false;}
        }
        private void CloseRewardsSummary(bool resume)
        {
            if(!IsRewardsSummaryOpen)return;
            rewardsSummary.gameObject.SetActive(false);summaryRewardIds=Array.Empty<string>();ReleasePause(resume);
        }
        private void DismissRewardsSummary(){if(!IsRewardsSummaryOpen)return;CloseRewardsSummary(true);AudioSignals.Popup(false);}
    }
}
