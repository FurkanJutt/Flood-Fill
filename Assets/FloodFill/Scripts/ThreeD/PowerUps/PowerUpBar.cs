using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.PowerUps
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.PowerUps", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodPowerUpBar3D")]
    public sealed class PowerUpBar : MonoBehaviour
    {
        public Button[] buttons;
        public Image[] backgrounds,icons;
        public UIState[] backgroundStates,iconStates;
        public TMP_Text[] quantities,names;
        private PowerUpController owner;
        private bool bound;
        private static readonly string[] Labels={"COLOR SWAP","SMART HINT","COLOR BLAST"};
        private void Awake()
        {
            for(int i=0;i<buttons.Length;i++){int index=i;buttons[i].onClick.AddListener(()=>
            {
                owner?.Select((PowerUpKind)index);
                TouchInput.PressFeedback(buttons[index].transform,.04f,owner!=null?owner.settings.selectionAnimationDuration:.15f);
            });}
        }
        private void OnEnable()
        {
            owner=FindAnyObjectByType<PowerUpController>();if(owner==null)return;
            owner.Changed+=Refresh;bound=true;Refresh();
        }
        private void OnDisable()
        {
            if(owner!=null&&bound){owner.Changed-=Refresh;owner.CancelActivePowerUp();}bound=false;
            foreach(var b in buttons)if(b!=null){b.transform.DOKill();}
        }
        public void Refresh()
        {
            if(owner==null||owner.settings==null)return;var settings=owner.settings;
            // Layout is authored in the prefab; refresh only live power-up state.
            for(int i=0;i<3;i++)
            {
                var kind=(PowerUpKind)i;var def=settings.Definition(kind);bool selected=owner.SelectedKind==kind;
                buttons[i].gameObject.SetActive(Tutorial.TutorialPolicy.Visible(kind));
                bool usable=owner.Available(kind);buttons[i].interactable=Tutorial.TutorialPolicy.AllowPower(kind)&&settings.enablePowerUpSystem&&def.enabled&&owner.CanSelect&&(usable||selected||!Tutorial.TutorialPolicy.Practice&&PowerUpInventory.Quantity(kind)==0);
                bool disabled=!buttons[i].interactable&&!selected;
                backgroundStates[i].ApplyState(selected,disabled);
                iconStates[i].ApplyState(selected,disabled);
                quantities[i].gameObject.SetActive(settings.showQuantityIndicators);
                if(settings.quantityFont!=null)quantities[i].font=settings.quantityFont;quantities[i].fontStyle=settings.quantityFontStyle;
                quantities[i].text=Tutorial.TutorialPolicy.ShowFree(kind)?"FREE":settings.Unlimited?"∞":Tutorial.TutorialPolicy.Quantity(kind).ToString();
                names[i].gameObject.SetActive(settings.showPowerUpNames);names[i].text=owner.State==PowerUpState.Calculating&&i==1?"CALCULATING…":Labels[i];
                if(owner.State!=PowerUpState.Calculating)icons[i].rectTransform.localRotation=Quaternion.identity;
            }
        }
        private void Update()
        {
            if(owner==null)return;
            if(owner.State==PowerUpState.Calculating)icons[1].rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Sin(Time.unscaledTime*4)*10);
            if(owner.CurrentHint!=null)owner.ui?.PulsePowerUpPalette(owner.settings.highlightPulseSpeed);
        }
    }
}
