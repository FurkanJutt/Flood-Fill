using FloodFill.ThreeD.Achievements;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Economy
{
    /// <summary>Authored tier selection for the claim popup; reward card layout stays as configured in the prefab.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAchievementRewardPopup3D")]
    public sealed class AchievementRewardPopup:MonoBehaviour
    {
        public Button[] tiers;
        public UIState[] tierStates;
        public Sprite filledStar,emptyStar;
        public Image tierConnectorFill;
        public TMP_Text[] rewardLabels;
        private EconomyUI controller;
        private AchievementDefinition definition;
        public void Initialize(EconomyUI owner)
        {
            controller=owner;
            for(int i=0;i<tiers.Length;i++){int n=i;tiers[i].onClick.AddListener(()=>{if(definition!=null&&n<definition.tiers.Count)controller.OpenRewardForTier(definition.tiers[n].id);});}
        }
#if UNITY_EDITOR
        public void Preview(EconomyUI owner)
        {
            controller=owner;
            var reward=new PendingReward{tierNumber=1,tierCount=3};
            owner.achievementName.text="Combo King";
            owner.achievementDescription.text="Achieve the maximum score multiplier on 10 consecutive moves.";
            owner.completedTier.text="TIER 1 COMPLETED";
            owner.claimFeedback.text="";
            var settings=Resources.Load<AchievementSettings>("FloodAchievements");
            if(settings!=null)owner.achievementIcon.sprite=settings.database!=null?settings.database.Icon("achievement.088")??settings.defaultIcon:settings.defaultIcon;
            if(!owner.BindRewardCards(new long[]{15,0,0,0,0,0,0}))return;
            Bind(null,reward);owner.claim.interactable=false;
        }
#endif
        public static float TierProgressFill(AchievementDefinition achievement,AchievementEngine engine)
        {
            if(achievement==null||engine==null||achievement.tiers.Count<2)return 0;
            for(int i=0;i<achievement.tiers.Count;i++)
            {
                var progress=engine.Progress(achievement,achievement.tiers[i]);
                if(progress.completed)continue;
                if(i==0)return 0;
                double previous=engine.Target(achievement,achievement.tiers[i-1]),target=engine.Target(achievement,achievement.tiers[i]);
                double fraction=0;
                if(progress.hasValue)
                {
                    if(System.Math.Abs(target-previous)>1e-8)fraction=(progress.value-previous)/(target-previous);
                    else if(target>0)fraction=achievement.metric==AchievementMetric.FastestSeconds?target/System.Math.Max(.001,progress.value):progress.value/target;
                }
                return ((i-1)+Mathf.Clamp01((float)fraction))/(achievement.tiers.Count-1f);
            }
            return 1;
        }
        public void Bind(AchievementDefinition d,PendingReward reward)
        {
            definition=d;var service=d!=null?AchievementService.Instance:null;
            int completedCount=0;
            for(int i=0;i<tiers.Length;i++)
            {
                bool exists=i<reward.tierCount;tiers[i].gameObject.SetActive(exists);if(!exists)continue;
                tiers[i].interactable=d!=null&&i<d.tiers.Count;
                bool complete=d!=null&&i<d.tiers.Count?service.Engine.Progress(d,d.tiers[i]).completed:(reward.eligible||reward.claimed)&&i<reward.tierNumber;
                if(complete)completedCount++;
                controller.achievementStars[i].sprite=complete?filledStar:emptyStar;
                tierStates[i].Apply(complete);
            }
            if(tierConnectorFill!=null)
            {
                tierConnectorFill.gameObject.SetActive(reward.tierCount>1);
                tierConnectorFill.fillAmount=d!=null?TierProgressFill(d,service.Engine):reward.tierCount>1?Mathf.Clamp01((completedCount-1f)/(reward.tierCount-1f)):0;
            }
        }
    }
}
