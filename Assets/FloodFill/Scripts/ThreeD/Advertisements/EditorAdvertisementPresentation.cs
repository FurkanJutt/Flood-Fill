#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Advertisements
{
    // Attached only to the SDK's instantiated mock Canvas. No SDK asset or game UI is edited.
    public sealed class EditorAdvertisementPresentation:MonoBehaviour
    {
        internal Button CloseButton {get;private set;}
        internal Button FailureButton {get;private set;}
        internal bool RewardEarned {get;private set;}
        Canvas canvas;Text closeLabel;Action unexpectedClose;float previousTimeScale;bool detached;
        internal static HashSet<Canvas> Snapshot()=>new HashSet<Canvas>(FindObjectsByType<Canvas>(FindObjectsInactive.Include));
        internal static EditorAdvertisementPresentation Attach(HashSet<Canvas> before,bool interstitial,float scale,Action removed,Action fail)
        {
            var root=FindObjectsByType<Canvas>().FirstOrDefault(c=>!before.Contains(c)&&(c.name.StartsWith("768x1024")||c.name.StartsWith("1024x768")));
            if(root==null)throw new InvalidOperationException("The installed Google SDK did not create its Editor mock prefab.");
            var view=root.gameObject.AddComponent<EditorAdvertisementPresentation>();view.canvas=root;view.previousTimeScale=scale;view.unexpectedClose=removed;
            // SDK countdown text overlaps its close button before earning. Labels must not
            // intercept pointer raycasts intended for the exposed cancellation control.
            foreach(var label in root.GetComponentsInChildren<Text>(true))label.raycastTarget=false;
            var buttons=root.GetComponentsInChildren<Button>(true);
            if(buttons.Length<2)throw new InvalidOperationException("The Google SDK mock is missing its close control.");
            view.CloseButton=buttons[1];view.closeLabel=view.CloseButton.GetComponentInChildren<Text>(true);
            view.CloseButton.gameObject.SetActive(true);view.CloseButton.interactable=true;
            view.CloseButton.onClick.AddListener(view.RestoreTimeScale);
            // The SDK countdown normally hides Close until earned. Exposing the SAME SDK
            // close control permits a real early cancellation, without invoking an earned callback.
            if(view.closeLabel!=null)view.closeLabel.text=interstitial?"Close Ad":"Cancel Ad";
            view.FailureButton=Instantiate(view.CloseButton,view.CloseButton.transform.parent,false);view.FailureButton.name="EditorSimulateAdFailure";
            view.FailureButton.onClick=new Button.ButtonClickedEvent();view.FailureButton.onClick.AddListener(()=>fail());
            var text=view.FailureButton.GetComponentInChildren<Text>(true);if(text!=null)text.text="Simulate Failure";
            var closeRect=(RectTransform)view.CloseButton.transform;var failRect=(RectTransform)view.FailureButton.transform;
            // Both SDK formats put Close against the left edge. A symmetric offset
            // from that edge pushes Failure off-screen on interstitials. Center the pair
            // within the existing SDK ad container, preserving its hierarchy/countdown.
            var parent=(RectTransform)closeRect.parent;
            float width=Mathf.Min(closeRect.rect.width,parent.rect.width*.42f),height=closeRect.rect.height;
            closeRect.anchorMin=closeRect.anchorMax=failRect.anchorMin=failRect.anchorMax=new Vector2(.5f,1);
            closeRect.sizeDelta=failRect.sizeDelta=new Vector2(width,height);
            closeRect.anchoredPosition=new Vector2(width*.55f,-height*.75f);
            failRect.anchoredPosition=new Vector2(-width*.55f,-height*.75f);
            view.FailureButton.transform.SetAsLastSibling();
            var group=root.GetComponent<CanvasGroup>();if(group==null)group=root.gameObject.AddComponent<CanvasGroup>();
            group.interactable=group.blocksRaycasts=true;group.ignoreParentGroups=true;
            view.BringToFront();return view;
        }
        internal void MarkEarned(){RewardEarned=true;if(closeLabel!=null)closeLabel.text="Close Ad";}
        internal void CloseSdk(){if(CloseButton!=null)CloseButton.onClick.Invoke();}
        void LateUpdate()
        {
            if(detached)return;
            // Countdown.Start runs after Show and hides this button; keep cancellation accessible.
            if(CloseButton!=null){CloseButton.gameObject.SetActive(true);CloseButton.interactable=true;}
            BringToFront();
        }
        void BringToFront()
        {
            if(canvas==null)return;
            int layer=canvas.sortingLayerID,value=SortingLayer.GetLayerValueFromID(layer);
            foreach(var other in FindObjectsByType<Canvas>())
                if(other!=canvas&&SortingLayer.GetLayerValueFromID(other.sortingLayerID)>value){layer=other.sortingLayerID;value=SortingLayer.GetLayerValueFromID(layer);}
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.overrideSorting=true;canvas.sortingLayerID=layer;canvas.sortingOrder=short.MaxValue;
            canvas.transform.SetAsLastSibling();
        }
        void RestoreTimeScale(){if(!EditorAdvertisementSimulation.EndingPlayMode)Time.timeScale=previousTimeScale;}
        internal void Detach()
        {
            detached=true;unexpectedClose=null;
            if(CloseButton!=null)CloseButton.onClick.RemoveListener(RestoreTimeScale);
            RestoreTimeScale();
            if(canvas!=null&&!EditorAdvertisementSimulation.EndingPlayMode)Destroy(canvas.gameObject);
        }
        void OnDestroy(){RestoreTimeScale();if(!detached&&!EditorAdvertisementSimulation.EndingPlayMode)unexpectedClose?.Invoke();}
    }
}
#endif
