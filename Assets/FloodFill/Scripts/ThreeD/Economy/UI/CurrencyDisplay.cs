using TMPro;
using UnityEngine;
namespace FloodFill.ThreeD.Economy
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodCurrencyDisplay3D")]
    public sealed class CurrencyDisplay:MonoBehaviour
    {
        public TMP_Text coins,diamonds;
        private void OnEnable(){EconomyService.Changed+=Refresh;Refresh();}
        private void OnDisable(){EconomyService.Changed-=Refresh;}
        public void Refresh()
        {
            if(!Application.isPlaying)return;
            bool ready=EconomyService.Ensure();
            if(coins!=null)coins.text=ready?EconomyService.Coins.ToString("N0"):"—";
            if(diamonds!=null)diamonds.text=ready?EconomyService.Diamonds.ToString("N0"):"—";
        }
    }
}
