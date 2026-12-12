#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Firebase.Firestore;
using FloodFill.ThreeD;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.RemoteServices.Announcements.Verification
{
    public static class AnnouncementVerification
    {
        static int checks;static void Check(bool ok,string name){checks++;if(!ok)throw new Exception(name);}
        static Announcement Row(string id="news",string scope="global")=>new Announcement{scope=scope,id=id,title="News",message="Hello",type="General",enabled=true,priority=10,revision=1,createdAt=1700000000,startsAt=1700000000,platform="All",showPopup=true,displayFrequency="Once",buttonText="OK",allowDismissPermanently=true};
        sealed class Fake:IAnnouncementProvider
        {
            public bool tester=true,fail;public int calls;public TaskCompletionSource<AnnouncementPage> delay;public List<Announcement> rows=new List<Announcement>();
            public Task<bool> Tester(string uid)=>Task.FromResult(tester);
            public Task<AnnouncementPage> Fetch(string scope,string uid,int maximum){calls++;if(fail)throw new IOException("offline");if(delay!=null)return delay.Task;return Task.FromResult(new AnnouncementPage{items=rows.Where(a=>a.scope==scope).Take(maximum).ToList(),truncated=rows.Count(a=>a.scope==scope)>maximum});}
            public Task<Announcement> Get(string scope,string uid,string id)=>Task.FromResult(rows.FirstOrDefault(a=>a.scope==scope&&a.id==id));
        }
        public static void BeginBatch()=>EditorApplication.delayCall+=Run;
        static async void Run()
        {
            GameObject go=null,canvas=null;string previous=ProfilePaths.EditorTestRoot;
            try
            {
                if(!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required");var path=Path.Combine(ProfilePaths.TestBase,"announcements-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(path);ProfilePaths.SetEditorTestRoot(path);
                var a=Row();Check(a.Valid,"valid schema");long now=1800000000;Check(a.Eligible(now,"Android",20,false),"global eligible");a.enabled=false;Check(!a.Eligible(now,"Android",20,false),"disabled");a.enabled=true;a.startsAt=now+1;Check(!a.Eligible(now,"Android",20,false),"scheduled");a.startsAt=1700000000;a.expiresAt=now;Check(!a.Eligible(now,"Android",20,false),"expired");a.expiresAt=0;a.platform="iOS";Check(!a.Eligible(now,"Android",20,false),"platform");a.platform="All";a.minBuild=21;Check(!a.Eligible(now,"Android",20,false),"minimum build");a.minBuild=0;a.maxBuild=19;Check(!a.Eligible(now,"Android",20,false),"maximum build");a.maxBuild=30;Check(!a.Eligible(now,"Android",-1,false),"unknown build conservatively denied");a.minBuild=-1;a.maxBuild=-1;
                foreach(var bad in new Action<Announcement>[] {r=>r.revision=0,r=>r.priority=1001,r=>r.title=new string('x',121),r=>r.message=new string('x',4001),r=>r.type="Command",r=>{r.minBuild=10;r.maxBuild=9;},r=>r.createdAt=long.MaxValue}){var row=Row();bad(row);Check(!row.Valid,"malformed rejected");}
                var dictionary=new Dictionary<string,object>{{"title","Title"},{"message","<b>plain</b>"},{"type","General"},{"enabled",true},{"priority",10L},{"revision",1L},{"createdAt",Timestamp.FromDateTime(new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc))},{"startsAt",Timestamp.FromDateTime(new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc))},{"platform","All"},{"showPopup",true},{"displayFrequency","Once"},{"buttonText","OK"},{"allowDismissPermanently",true}};
                Check(Announcement.Parse("global","parsed",dictionary).message=="<b>plain</b>","plain text retained without execution");dictionary["revision"]=1.5;bool rejected=false;try{Announcement.Parse("global","bad",dictionary);}catch{rejected=true;}Check(rejected,"floating revision rejected");
                var low=Row("low");low.priority=1;var high=Row("high");high.priority=100;var tie=Row("aaa");tie.priority=100;Check(Announcement.Ordered(new[]{low,high,tie}).Select(x=>x.id).SequenceEqual(new[]{"aaa","high","low"}),"deterministic ordering");
                var h=new AnnouncementHistory("alice");Check(h.AutoEligible(a,"session"),"Once initial");h.Presented(a,"session",true);Check(h.State(a).read&&!h.AutoEligible(a,"session"),"presented read and session");Check(h.AutoEligible(a,"next"),"interrupted Once not acknowledged");h.Acknowledge(a,false);Check(!new AnnouncementHistory("alice").AutoEligible(a,"next"),"acknowledgement survives restart");a.revision++;Check(h.AutoEligible(a,"next")&&!h.State(a).read,"revision fresh");
                foreach(var frequency in new[]{"EverySession","UntilDismissed","InboxOnly"}){a=Row(frequency);a.displayFrequency=frequency;Check(h.AutoEligible(a,"one")== (frequency!="InboxOnly"),frequency+" initial");h.Presented(a,"one",true);Check(!h.AutoEligible(a,"one"),frequency+" session cap");Check(h.AutoEligible(a,"two")== (frequency!="InboxOnly"),frequency+" next session");h.Acknowledge(a,true);Check(!h.AutoEligible(a,"three"),frequency+" permanent");}
                a=Row("markall");h.MarkAll(new[]{a});Check(h.State(a).read&&!h.State(a).acknowledged&&!h.State(a).dismissed&&h.AutoEligible(a,"next"),"mark all read only");a.showPopup=false;Check(!h.AutoEligible(a,"next"),"showPopup overrides");a=Row();h.Cache(new[]{a,Row("secret","tester"),Row("private","personal")});Check(h.Cached().Count()==1,"public cache only");Check(!new AnnouncementHistory("bob").State(a).read,"account history isolation");var other=new AnnouncementHistory("bob");other.Presented(a,"session",false);h.Reset();Check(!h.State(a).read&&new AnnouncementHistory("bob").State(a).read,"history reset affects current UID only");
                foreach(string type in Announcement.Types){var typed=Row();typed.type=type;Check(typed.Valid,"supported type "+type);}
                var guarded=Row("not-dismissable");guarded.allowDismissPermanently=false;h.Acknowledge(guarded,true);Check(!h.State(guarded).dismissed,"permanent dismissal requires permission");
                dictionary["revision"]=1L;foreach(string field in dictionary.Keys.ToArray()){var invalid=new Dictionary<string,object>(dictionary);invalid.Remove(field);bool denied=false;try{Announcement.Parse("global","invalid",invalid);}catch{denied=true;}Check(denied,"missing required field "+field);}
                dictionary["revision"]=1L;dictionary["createdAt"]="2026-01-01";bool timeRejected=false;try{Announcement.Parse("global","badtime",dictionary);}catch{timeRejected=true;}Check(timeRejected,"timestamp string rejected");
                go=new GameObject("AnnouncementTest");var service=go.AddComponent<AnnouncementService>();var fake=new Fake{rows=new List<Announcement>{Row(),Row("tester","tester"),Row("personal","personal")}};service.VerifyWith(fake,"alice");service.Refresh();Check(service.Items.Count==3&&fake.calls==3,"all audiences fetched");fake.tester=false;service.Refresh();Check(service.Items.All(x=>x.scope!="tester"),"fresh role removal");service.verificationOnline=false;service.Filter();Check(service.Items.Count==1&&service.Items[0].scope=="global","offline private hidden");service.verificationOnline=true;fake.fail=true;service.Refresh();Check(service.Items.All(x=>!x.Private)&&service.LastError.Length>0,"failed server read removes private");fake.fail=false;fake.delay=new TaskCompletionSource<AnnouncementPage>();service.Refresh();int calls=fake.calls;service.Refresh();Check(fake.calls==calls,"no overlapping refresh");service.VerifyWith(fake,"bob");fake.delay.SetResult(new AnnouncementPage{items=new List<Announcement>{Row("alice-secret","personal")}});await Task.Yield();Check(service.Items.Count==0,"stale account callback discarded");Check(!service.Current("alice",service.Epoch),"account generation protection");
                fake.delay=null;fake.rows.Add(Row("second"));service.configuration=UnityEngine.Object.Instantiate(service.configuration);service.configuration.maximumAnnouncementDocumentsPerAudience=1;service.Refresh();Check(service.Truncated&&service.Items.Count(x=>x.scope=="global")==1,"bounded queries report truncation");
                fake.tester=true;service.configuration.maximumAnnouncementDocumentsPerAudience=30;service.Refresh();var privateRow=service.Items.First(x=>x.scope=="tester");fake.tester=false;var removed=await service.ValidateForPresentation(privateRow);Check(removed==null&&service.Items.All(x=>x.scope!="tester"),"private details revalidate revoked role");
                service.verificationReady=false;service.Filter();Check(service.Items.Count==0,"unverified account suppresses all content");
                canvas=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/Prefabs/UI/FloodFillCanvas.prefab"));var view=canvas.GetComponentInChildren<AnnouncementsUI>(true);Check(view!=null&&view.rowPrefab!=null&&view.typeIcons.Length==6&&view.typeIcons.All(x=>x!=null),"authored references and type icons");Check(view.content.GetComponentInParent<ScrollRect>(true)!=null&&view.message.GetComponentInParent<ScrollRect>(true)!=null,"list and long message scroll");Check(view.message.richText==false&&view.title.richText==false,"plain text components");view.PreviewScreen();Check(view.IsOpen&&view.content.childCount==6,"screen previews all types");for(int i=0;i<6;i++){view.PreviewPopup();Check(view.popup.activeSelf&&view.title.text.StartsWith(Announcement.Types[i]),"popup type preview "+i);}view.message.ForceMeshUpdate(true,true);Check(AnnouncementsUI.Examples()[4].message.Length<=4000,"long example bounded");view.CloseForNavigation();Check(!view.IsOpen,"navigation closes without acknowledgement");Check(canvas.GetComponentsInChildren<Button>(true).Any(b=>b.name=="AnnouncementsButton"),"menu entry");var entrance=canvas.GetComponentInChildren<MainMenuEntrance>(true);Check(entrance.elements.Count(t=>t!=null&&t.name=="AnnouncementsButton")==1&&entrance.elements.Count(t=>t!=null&&t.name=="RewardInboxButton")==1,"new and original menu animation entries preserved");
                File.WriteAllText("/tmp/FloodAnnouncementVerification.txt","PASS: "+checks+" checks. Schema, targeting, frequencies, revision/history, public-only cache, role revocation, offline private suppression, bounded audience requests, stale/duplicate protection and authored UI/previews.");EditorApplication.Exit(0);
            }
            catch(Exception e){File.WriteAllText("/tmp/FloodAnnouncementVerification.txt","FAIL: "+e);Debug.LogException(e);EditorApplication.Exit(1);}
            finally{if(canvas!=null)UnityEngine.Object.DestroyImmediate(canvas);if(go!=null)UnityEngine.Object.DestroyImmediate(go);ProfilePaths.SetEditorTestRoot(previous);}
        }
    }
}
#endif
