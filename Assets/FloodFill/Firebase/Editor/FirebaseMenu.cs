using UnityEditor;
using UnityEngine;
namespace FloodFill.RemoteServices.Editor
{
    public sealed class FirebaseMenu:EditorWindow
    {
        [MenuItem("Tools/Flood Fill/Firebase Menu")]
        public static void Open()=>GetWindow<FirebaseMenu>("Firebase");
        Vector2 scroll;
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            var asset=FirebaseConfiguration.Asset;
            if(asset==null)EditorGUILayout.HelpBox("Firebase configuration has not been authored.",MessageType.Error);
            else{var serialized=new SerializedObject(asset);serialized.Update();var property=serialized.GetIterator();property.NextVisible(true);while(property.NextVisible(false))EditorGUILayout.PropertyField(property,true);serialized.ApplyModifiedProperties();}
            EditorGUILayout.HelpBox("Firebase supplements Play Games; it does not replace Saved Games. Publish the reviewed firestore.rules manually. Editor previews never access production Firebase.",MessageType.Info);
            if(Application.isPlaying&&FirebasePlayerService.Instance!=null)
            {
                EditorGUILayout.SelectableLabel(FirebasePlayerService.Instance.Diagnostics(),GUILayout.Height(260));
                if(GUILayout.Button("Retry Firebase Authentication"))FirebasePlayerService.Instance.RetryAuthentication();
                if(GUILayout.Button("Synchronize Player Summary"))FirebasePlayerService.Instance.SynchronizeProfile();
                if(GUILayout.Button("Refresh Reward Inbox"))FirebasePlayerService.Instance.RefreshInbox();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
