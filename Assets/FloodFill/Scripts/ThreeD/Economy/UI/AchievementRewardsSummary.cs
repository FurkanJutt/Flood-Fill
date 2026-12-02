using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Economy
{
    /// <summary>Combined pending reward quantities, using an authored card layout.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAchievementRewardsSummary3D")]
    public sealed class AchievementRewardsSummary:MonoBehaviour
    {
        public RectTransform panel;
        public EconomyRewardCard[] cards;
        public Button claimAll,close;
        public TMP_Text feedback,empty;
        public void Bind(long[] totals,EconomyVisuals visuals)
        {
            int slot=0;
            for(int kind=0;kind<totals.Length;kind++)if(totals[kind]>0)cards[slot++].Bind(visuals.Icon(kind),totals[kind],kind);
            for(int i=slot;i<cards.Length;i++)cards[i].gameObject.SetActive(false);
            empty.gameObject.SetActive(slot==0);claimAll.interactable=slot>0;
        }
    }
}
