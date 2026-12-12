using System;
using System.Threading.Tasks;
using Firebase.Messaging;

namespace FloodFill.RemoteServices.Messaging
{
    [Serializable] public sealed class PushNotice
    {
        public string id,title,body,receivedUtc;
        public bool opened,preview;
    }
    public interface IMessagingPlatform
    {
        bool Supported{get;}
        event Action<string> Token,Installation;
        event Action<PushNotice> Received;
        Task StartAsync();
        Task RegisterAsync();
        void Stop();
    }
    internal sealed class FirebaseMessagingPlatform:IMessagingPlatform
    {
        public bool Supported
        {
            get{
#if UNITY_ANDROID && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }
        public event Action<string> Token,Installation;
        public event Action<PushNotice> Received;
        bool subscribed;
        public Task StartAsync()
        {
            if(subscribed)return Task.CompletedTask;
            subscribed=true;
            try
            {
            // Explicit registration, after the existing shared Firebase dependency task.
            FirebaseMessaging.RegistrationOnInitEnabled=false;
#pragma warning disable CS0618
            FirebaseMessaging.TokenRegistrationOnInitEnabled=false;
            FirebaseMessaging.TokenReceived+=OnToken;
#pragma warning restore CS0618
            FirebaseMessaging.RegistrationReceived+=OnInstallation;
            FirebaseMessaging.MessageReceived+=OnMessage;
            }
            catch{Stop();throw;}
            return Task.CompletedTask;
        }
        // 14.2 exposes registered Installation IDs directly. The Console accepts
        // these IDs; no newer Installations package or deprecated token fetch is needed.
        public Task RegisterAsync()=>FirebaseMessaging.RegisterAsync();
        void OnToken(object sender,TokenReceivedEventArgs e)=>Token?.Invoke(e.Token);
        void OnInstallation(object sender,RegistrationReceivedEventArgs e)=>Installation?.Invoke(e.InstallationId);
        void OnMessage(object sender,MessageReceivedEventArgs e)
        {
            // Copy managed strings before the SDK callback returns. Do not retain
            // the native message, execute data commands, open links or change saves.
            var message=e.Message;var notification=message?.Notification;
            if(notification==null)return;
            Received?.Invoke(new PushNotice{id=message.MessageId,title=notification.Title,body=notification.Body,opened=message.NotificationOpened,receivedUtc=DateTime.UtcNow.ToString("O")});
        }
        public void Stop()
        {
            if(!subscribed)return;subscribed=false;
#pragma warning disable CS0618
            FirebaseMessaging.TokenReceived-=OnToken;
#pragma warning restore CS0618
            FirebaseMessaging.RegistrationReceived-=OnInstallation;
            FirebaseMessaging.MessageReceived-=OnMessage;
        }
    }
}
