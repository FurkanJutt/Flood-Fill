using FloodFill.ThreeD.Achievements;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Economy
{
    /// <summary>Authored tier selection for the claim popup; reward card layout stays as configured in the prefab.</summary>
    public sealed class FloodAchievementRewardPopup3D:MonoBehaviour
    {
        public Button[] tiers;
        public FloodFillUIState3D[] tierStates;
        public Sprite filledStar,emptyStar;
        public TMP_Text[] rewardLabels;
        private FloodEconomyUI3D controller;
        private AchievementDefinition definition;
        public void Initialize(FloodEconomyUI3D owner)
        {
            controller=owner;
            for(int i=0;i<tiers.Length;i++){int n=i;tiers[i].onClick.AddListener(()=>{if(definition!=null&&n<definition.tiers.Count)controller.OpenRewardForTier(definition.tiers[n].id);});}
        }
#if UNITY_EDITOR
        public void Preview(FloodEconomyUI3D owner)
        {
            controller=owner;
            var reward=new FloodPendingReward3D{tierNumber=1,tierCount=3};
            owner.achievementName.text="Combo King";
            owner.achievementDescription.text="Achieve the maximum score multiplier on 10 consecutive moves.";
            owner.completedTier.text="TIER 1 COMPLETED";
            owner.claimFeedback.text="";
            var settings=Resources.Load<FloodAchievementSettings>("FloodAchievements");
            if(settings!=null)owner.achievementIcon.sprite=settings.database!=null?settings.database.Icon("achievement.088")??settings.defaultIcon:settings.defaultIcon;
            if(!owner.BindRewardCards(new long[]{15,0,0,0,0,0,0}))return;
            Bind(null,reward);owner.claim.interactable=false;
        }
#endif
        public void Bind(AchievementDefinition d,FloodPendingReward3D reward)
        {
            definition=d;var service=d!=null?FloodAchievementService.Instance:null;
            for(int i=0;i<tiers.Length;i++)
            {
                bool exists=i<reward.tierCount;tiers[i].gameObject.SetActive(exists);if(!exists)continue;
                var saved=d!=null&&i<d.tiers.Count?FloodEconomyService3D.Reward(d.tiers[i].id):null;
                tiers[i].interactable=saved!=null&&saved.eligible&&!saved.claimed&&!saved.legacyClaimAmbiguous;
                bool complete=saved!=null&&saved.eligible||(d!=null&&i<d.tiers.Count?service.Engine.Progress(d,d.tiers[i]).completed:i<reward.tierNumber);
                controller.achievementStars[i].sprite=complete?filledStar:emptyStar;
                tierStates[i].Apply(i==reward.tierNumber-1);
            }

        }
    }
}
