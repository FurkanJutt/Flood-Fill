using DG.Tweening;
using FloodFill.ThreeD;
using TMPro;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace FloodFill.RemoteServices.Messaging
{
    // Authored from the existing notification prefab, with the same fade motion.
    // Runs after existing notifications, giving achievements/content notices priority.
    [DefaultExecutionOrder(200)]
    public sealed class MessagingNotificationView:MonoBehaviour
    {
        public CanvasGroup panel;public TMP_Text title,body;
        MobileUI owner;PushNotice current;float elapsed;int shownFrame;bool closing;
        void Awake(){owner=GetComponentInParent<MobileUI>();panel.gameObject.SetActive(false);title.richText=body.richText=false;}
        void Update()
        {
            var service=MessagingService.Instance;var notice=service?.Peek();
            if(notice==null){if(current!=null)Hide();return;}
            if(current!=null&&Time.frameCount>shownFrame&&Pressed()){service?.Complete(current.id);Hide();return;}
            bool permitted=service!=null&&(service.PermissionStatus==NotificationPermissionState.Allowed||notice?.preview==true&&FirebasePlayerService.DevelopmentAllowed);
            if(owner==null||!owner.MessagingMainMenuSafePoint||!permitted||service.PermissionRequestPending){Hide();return;}
            if(current==null)
            {
                if(notice==null)return;current=notice;elapsed=0;shownFrame=Time.frameCount;closing=false;
                title.text=notice.title;body.text=notice.body;panel.gameObject.SetActive(true);panel.alpha=0;panel.blocksRaycasts=panel.interactable=false;panel.DOFade(1,.2f).SetUpdate(true);
            }
            if(closing)return;elapsed+=Time.unscaledDeltaTime;
            if(elapsed>=4||Time.frameCount>shownFrame&&Pressed())
            {
                closing=true;string id=current.id;
                panel.DOFade(0,.15f).SetUpdate(true).OnComplete(()=>{service.Complete(id);Hide();});
            }
        }
        static bool Pressed()
        {
#if ENABLE_INPUT_SYSTEM
            if(Mouse.current?.leftButton.wasPressedThisFrame==true)return true;
            if(Touchscreen.current!=null)foreach(var touch in Touchscreen.current.touches)if(touch.press.wasPressedThisFrame)return true;
            return false;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }
        void Hide(){if(panel==null)return;panel.DOKill();panel.alpha=0;panel.gameObject.SetActive(false);current=null;closing=false;}
        void OnDisable()=>Hide();
    }
}
