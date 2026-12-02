using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Economy
{
    /// <summary>Combined pending reward quantities, using an authored card layout.</summary>
    public sealed class FloodAchievementRewardsSummary3D:MonoBehaviour
    {
        public RectTransform panel;
        public FloodEconomyRewardCard3D[] cards;
        public Button claimAll,close;
        public TMP_Text feedback,empty;
        public void Bind(long[] totals,FloodEconomyVisuals3D visuals)
        {
            int slot=0;
            for(int kind=0;kind<totals.Length;kind++)if(totals[kind]>0)cards[slot++].Bind(visuals.Icon(kind),totals[kind],kind);
            for(int i=slot;i<cards.Length;i++)cards[i].gameObject.SetActive(false);
            empty.gameObject.SetActive(slot==0);claimAll.interactable=slot>0;
        }
    }
}
