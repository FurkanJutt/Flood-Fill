using FloodFill.CloudSave;
using FloodFill.PlatformServices;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.Account
{
    public sealed class AccountSettingsPage:MonoBehaviour
    {
        public TMP_Text information,feedback;
        public TMP_InputField username;
        public Button save,signIn;
        string context,savedName,notice;double next;
        void OnEnable(){Reload();Refresh();}
        void Update(){if(Time.realtimeSinceStartupAsDouble>=next)Refresh();}
        void Reload()
        {
            context=AccountProfile.EditContext;savedName=AccountProfile.Username;
            username.SetTextWithoutNotify(savedName);notice=null;
        }
        void Refresh()
        {
            next=Time.realtimeSinceStartupAsDouble+.35;
            if(context!=AccountProfile.EditContext){Reload();notice="Account changed. The username has been refreshed.";}
            else if(savedName!=AccountProfile.Username){Reload();notice="The cloud profile has been refreshed.";}
            var auth=GooglePlayGamesManager.Instance;var cloud=CloudSaveService.Instance;
            bool connected=auth?.IsAuthenticated==true,editable=AccountProfile.CanEdit;
            information.text=connected?"GOOGLE PLAY GAMES\n"+auth.DisplayName+"\nPLAYER ID\n"+auth.PlayerId:"GOOGLE PLAY GAMES\nNot connected · local profile";
            bool valid=AccountProfile.Normalize(username.text,out var normalized,out var validation);
            username.interactable=editable;save.interactable=editable&&valid&&normalized!=savedName;
            signIn.interactable=auth?.CanManuallyAuthenticate==true;
            signIn.gameObject.SetActive(!connected);
            string sync=cloud==null?"Saved on this device.":cloud.PendingDecision?"Review saved progress in Cloud Settings before editing.":cloud.Busy?"Cloud synchronization in progress...":!connected?"Sign in to Google Play Games to back up your username.":!cloud.Available?"Cloud backup is unavailable. Your username is saved on this device.":cloud.Metadata?.dirty==true?"Saved on this device. Cloud backup pending.":(!string.IsNullOrEmpty(cloud.Metadata?.lastUploadUtc)||!string.IsNullOrEmpty(cloud.Metadata?.lastDownloadUtc))?"Your profile is backed up to Google Play.":"Your profile will back up when cloud synchronization is available.";
            string message=string.IsNullOrEmpty(notice)&&username.text.Length>0&&!valid?validation:notice;
            feedback.text=(string.IsNullOrEmpty(message)?"":message+"\n")+sync;
        }
        public void Changed(string value){notice=null;Refresh();}
        public void SaveUsername()
        {
            if(!AccountProfile.TrySave(username.text,context,out var error)){notice=error;Refresh();return;}
            savedName=AccountProfile.Username;username.SetTextWithoutNotify(savedName);username.DeactivateInputField();notice="Username saved.";
            var cloud=CloudSaveService.Instance;
            if(cloud!=null&&cloud.Available&&GooglePlayGamesManager.Instance?.IsAuthenticated==true)cloud.RequestSynchronization();
            Refresh();
        }
        public void SignIn()=>GooglePlayGamesManager.Instance?.ManuallyAuthenticate();
    }
}
