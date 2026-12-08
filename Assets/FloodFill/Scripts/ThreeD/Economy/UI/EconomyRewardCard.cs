using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Economy
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodEconomyRewardCard3D")]
    public sealed class EconomyRewardCard:MonoBehaviour
    {
        public Image icon;
        public TMP_Text quantity;
        public int Kind {get;private set;}=-1;
        private static readonly string[] Names={"COINS","DIAMONDS","COLOR MERGE","SMART HINT","COLOR BLAST","UNDO","AUTO SOLVER"};
        public TMP_Text RewardLabel
        {
            get{foreach(var text in GetComponentsInChildren<TMP_Text>(true))if(text!=quantity&&text.name=="RewardName")return text;return null;}
        }
        public void Bind(Sprite sprite,long count,int kind=-1)
        {
            Kind=kind;gameObject.SetActive(count>0);
            if(icon==null){var child=transform.Find("Icon");if(child!=null)icon=child.GetComponent<Image>();}
            if(quantity==null){var child=transform.Find("Quantity");if(child!=null)quantity=child.GetComponent<TMP_Text>();}
            if(icon!=null)icon.sprite=sprite;
            if(quantity!=null)quantity.text="+"+count.ToString("N0");
            var label=RewardLabel;if(label!=null)label.text=kind>=0&&kind<Names.Length?Names[kind]:"";
        }
    }
}
