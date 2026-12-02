using System;
using FloodFill.ThreeD.Economy;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Achievements
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Achievements", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAchievementCard")]
    public sealed class AchievementCard:MonoBehaviour
    {
        public Image icon,progressFill;
        public Image[] stars=new Image[3];
        public TMP_Text title,requirement,progressText,tierText,rewardText;
        public Button button;
        public UIState rewardState;
        public AchievementDefinition Definition {get;private set;}
        private Action<AchievementDefinition> selected;
        private void Awake(){FloodFill.ThreeD.Audio.AudioManager.Instance?.BindControl(button,"ACHIEVEMENT",false);button.onClick.AddListener(()=>{TouchInput.PressFeedback(button.transform);selected?.Invoke(Definition);});}
        public void Bind(AchievementDefinition d,AchievementService service,Action<AchievementDefinition> onSelected)
        {
            SetRewardHighlight(false);
            Definition=d;selected=onSelected;var engine=service.Engine;int completed=0;AchievementTier active=null;
            foreach(var tier in d.tiers){if(engine.Progress(d,tier).completed)completed++;else if(active==null)active=tier;}
            bool hidden=IsHidden(d,engine,service.settings),done=completed==d.tiers.Count;
            title.text=hidden?"HIDDEN ACHIEVEMENT":d.name;icon.sprite=hidden?service.settings.hiddenIcon:service.Icon(d);
            int filled=hidden?0:AchievementValidation.FilledStars(d.tiers.Count,completed);
            for(int i=0;i<3;i++){stars[i].sprite=(!hidden&&d.tiers.Count==3?engine.Progress(d,d.tiers[i]).completed:i<filled)?service.settings.filledStar:service.settings.emptyStar;stars[i].color=Color.white;}
            if(rewardText!=null)rewardText.text="";
            if(hidden){requirement.text="Keep playing to discover this achievement.";progressText.text="???";tierText.text="HIDDEN";progressFill.fillAmount=0;return;}
            if(service.settings.enableRewardUI)
            {
                bool pending=false;
                foreach(var tier in d.tiers){var reward=EconomyService.Reward(tier.id);pending|=reward!=null&&reward.eligible&&!reward.claimed&&!reward.legacyClaimAmbiguous;}
                SetRewardHighlight(pending);
            }
            if(active==null)active=d.tiers[d.tiers.Count-1];var p=engine.Progress(d,active);
            requirement.text=active.description;tierText.text=done?"COMPLETED":"TIER "+(d.tiers.IndexOf(active)+1)+" OF "+d.tiers.Count;
            tierText.color=done?new Color(.2f,1,.65f):new Color(.65f,.8f,1);
            double value=p.hasValue?p.value:0;bool minimum=d.metric==AchievementMetric.FastestSeconds;
            progressText.text=done?"COMPLETE":minimum?(p.hasValue?value.ToString("0.#")+"s / "+engine.Target(d,active).ToString("0.#")+"s":"BEST — / "+engine.Target(d,active)+"s"):Math.Min(value,engine.Target(d,active)).ToString("0.##")+" / "+engine.Target(d,active).ToString("0.##");
            if(!done&&d.calculation==AchievementCalculation.Percentage)progressText.text+="%";
            progressFill.fillAmount=done?1:minimum?(p.hasValue?(float)Math.Min(1,engine.Target(d,active)/Math.Max(.001,value)):0):(float)Math.Min(1,value/engine.Target(d,active));
        }
        private void SetRewardHighlight(bool pending)
        {
            if(rewardState!=null)rewardState.Apply(pending);
        }
        public static bool IsHidden(AchievementDefinition d,AchievementEngine engine,AchievementSettings settings)
        {if(!d.hidden)return false;foreach(var t in d.tiers)if(engine.Progress(d,t).completed)return false;return true;}
        public void PopStars(){foreach(var star in stars){star.transform.DOKill();star.transform.localScale=Vector3.one;star.transform.DOPunchScale(Vector3.one*.12f,.25f,3,.6f).SetUpdate(true);}}
    }
}
