using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FloodFill.CloudSave;
using FloodFill.ThreeD;
using UnityEngine;

namespace FloodFill.RemoteServices.Announcements
{
    public sealed class AnnouncementHistory
    {
        [Serializable] sealed class Data {public int version=1;public string uid;public List<AnnouncementReadState> states=new List<AnnouncementReadState>();public List<Announcement> publicCache=new List<Announcement>();}
        Data data;readonly string path,uid;
        public AnnouncementHistory(string uid)
        {
            if(string.IsNullOrEmpty(uid))throw new InvalidOperationException("An authenticated announcement account is required.");this.uid=uid;
            path=Path.Combine(ProfilePaths.DevicePath,"announcements-state-v1",CloudProfileStorage.Hash(uid)+".json");
            if(File.Exists(path)&&new FileInfo(path).Length>8*1024*1024)throw new InvalidDataException("Announcement history exceeds the safe size limit; existing file is preserved.");
            data=File.Exists(path)?JsonUtility.FromJson<Data>(File.ReadAllText(path)):new Data{uid=uid};
            if(data==null||data.version!=1||data.uid!=uid||data.states==null||data.states.Count>5000||data.publicCache==null||data.publicCache.Count>100||data.states.Any(s=>s==null||string.IsNullOrEmpty(s.key)||s.revision<=0)||data.states.Select(s=>s.key).Distinct().Count()!=data.states.Count)throw new InvalidDataException("Announcement history requires review; existing file is preserved.");
        }
        public AnnouncementReadState State(Announcement a)=>data.states.FirstOrDefault(s=>s.key==a.Key&&s.revision==a.revision)??new AnnouncementReadState{key=a.Key,revision=a.revision};
        public bool AutoEligible(Announcement a,string session)
        {var state=State(a);return a.showPopup&&a.displayFrequency!="InboxOnly"&&!state.dismissed&&state.lastSession!=session&&(a.displayFrequency!="Once"||!state.acknowledged);}
        public void Presented(Announcement a,string session,bool automatic)
        {Change(a,s=>{s.read=true;if(automatic)s.lastSession=session;});}
        public void Acknowledge(Announcement a,bool permanent)=>Change(a,s=>{s.read=true;s.acknowledged=true;if(permanent&&a.allowDismissPermanently)s.dismissed=true;});
        public void MarkAll(IEnumerable<Announcement> rows)
        {var backup=JsonUtility.ToJson(data);try{foreach(var a in rows)Mutable(a).read=true;Save();}catch{data=JsonUtility.FromJson<Data>(backup);throw;}}
        public void Cache(IEnumerable<Announcement> rows)
        {var backup=data.publicCache;try{data.publicCache=rows.Where(a=>a.scope=="global"&&a.Valid).Take(100).ToList();Save();}catch{data.publicCache=backup;throw;}}
        public IEnumerable<Announcement> Cached()=>data.publicCache.Where(a=>a!=null&&a.scope=="global"&&a.Valid);
        public void Reset(){var backup=data.states;try{data.states=new List<AnnouncementReadState>();Save();}catch{data.states=backup;throw;}}
        void Change(Announcement a,Action<AnnouncementReadState> change)
        {var backup=JsonUtility.ToJson(data);try{change(Mutable(a));Save();}catch{data=JsonUtility.FromJson<Data>(backup);throw;}}
        AnnouncementReadState Mutable(Announcement a)
        {var old=data.states.FirstOrDefault(s=>s.key==a.Key);if(old!=null&&old.revision==a.revision)return old;if(old!=null)data.states.Remove(old);if(data.states.Count>=5000)throw new InvalidOperationException("Announcement read history is full.");var state=new AnnouncementReadState{key=a.Key,revision=a.revision};data.states.Add(state);return state;}
        void Save()=>CloudProfileStorage.AtomicText(path,JsonUtility.ToJson(data));
    }
}
