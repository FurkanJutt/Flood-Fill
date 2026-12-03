using UnityEngine;
using TMPro;
using UnityEngine.UI;
namespace FloodFill.ThreeD.PowerUps
{
    [RequireComponent(typeof(Button))]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.PowerUps", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodUndoButton3D")]
    public sealed class UndoButton:MonoBehaviour
    {
        public RectTransform powerUpRow;
        public TMP_Text quantity;
        public Vector2 buttonSize=new Vector2(92,82);
        public float spacing=16;
        private CanvasGroup visibility;
        private Button button;
        private GameManager game;
        private void Awake()
        {
            visibility=GetComponent<CanvasGroup>();if(visibility==null)visibility=gameObject.AddComponent<CanvasGroup>();
            button=GetComponent<Button>();
            button.onClick.AddListener(()=>{if(game!=null&&game.PowerUps!=null&&game.PowerUps.TryUndo())TouchInput.PressFeedback(transform);});
        }
        private void OnEnable(){game=FindAnyObjectByType<GameManager>();}
        public void Position()
        {
            if(powerUpRow==null)return;
            var parent=powerUpRow.parent as RectTransform;
            if(parent!=null&&parent.rect.width>0&&powerUpRow.anchoredPosition.x+powerUpRow.rect.width*(1-powerUpRow.pivot.x)+spacing+buttonSize.x>parent.rect.xMax-16)
            {
                float width=Mathf.Min(powerUpRow.rect.width,parent.rect.width-32-spacing-buttonSize.x);
                powerUpRow.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,Mathf.Max(300,width));
                powerUpRow.anchoredPosition=new Vector2(-(spacing+buttonSize.x)*.5f,powerUpRow.anchoredPosition.y);
            }
            var rect=(RectTransform)transform;
            rect.anchorMin=powerUpRow.anchorMin;rect.anchorMax=powerUpRow.anchorMax;rect.pivot=new Vector2(.5f,.5f);rect.sizeDelta=buttonSize;
            rect.anchoredPosition=new Vector2(powerUpRow.anchoredPosition.x+powerUpRow.rect.width*(1-powerUpRow.pivot.x)+spacing+buttonSize.x*.5f,powerUpRow.anchoredPosition.y);
        }
        private void LateUpdate()
        {
            if(game==null)game=FindAnyObjectByType<GameManager>();
            bool shown=Tutorial.TutorialPolicy.Visible(PowerUpKind.Undo);visibility.alpha=shown?1:0;visibility.blocksRaycasts=shown;
            button.interactable=shown&&Tutorial.TutorialPolicy.AllowPower(PowerUpKind.Undo)&&game!=null&&(game.CanUndoLastMove||game.PowerUps!=null&&game.PowerUps.CanSelect&&!Tutorial.TutorialPolicy.Practice&&PowerUpInventory.Quantity(PowerUpKind.Undo)==0);
            if(quantity!=null&&game!=null&&game.PowerUps!=null&&game.PowerUps.settings!=null)
            {
                var settings=game.PowerUps.settings;
                quantity.gameObject.SetActive(settings.showQuantityIndicators);
                quantity.text=Tutorial.TutorialPolicy.ShowFree(PowerUpKind.Undo)?"FREE":settings.Unlimited?"∞":Tutorial.TutorialPolicy.Quantity(PowerUpKind.Undo).ToString();
                quantity.fontStyle=settings.quantityFontStyle;
                if(settings.quantityFont!=null)quantity.font=settings.quantityFont;
            }
        }
    }
}
