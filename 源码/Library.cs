using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.Serialization.Json;

namespace Leitschm {
public class Entry {
    static readonly char[] Separators={' ', '\t', '\n', '\r', ',', '，','、',';','；','#'};
    static readonly string[] Empty=new string[0];
    public string Id, Title, Body, Group, Tags, Keywords;
    public bool Combo, Fav, Mine;
    string parsedTags;
    string[] labels=Empty;
    internal string[] Labels {
        get{
            if(parsedTags!=Tags){labels=Split(Tags);parsedTags=Tags;}
            return labels;
        }
    }
    public Entry Clone() { return (Entry)MemberwiseClone(); }
    public static string[] Split(string s) {
        if(String.IsNullOrEmpty(s))return Empty;
        return s.Split(Separators,StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    public static string Lines(string s) {return s.Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n");}
    public bool MatchFilters(HashSet<string> groups,HashSet<string> tags) {
        if (groups!=null && groups.Count>0 && !groups.Contains(Group)) return false;
        if (tags==null||tags.Count==0||Combo&&tags.Contains(Library.ComboTag))return true;
        foreach(string label in Labels)if(tags.Contains(label))return true;
        return false;
    }
    static bool Has(string text,string key){return text!=null&&text.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0;}
    public bool MatchKeys(string[] keys) {
        foreach(string key in keys){
            if(Has(Title,key)||Has(Group,key)||Has(Tags,key)||Has(Keywords,key))continue;
            if(Combo&&Has(Library.ComboTag,key))continue;
            if(!Has(Body,key))return false;
        }
        return true;
    }
}
public class Library {
    public const string DefaultGroup="Default",ComboTag="组合";
    public int Version=2;
    public List<string> Pins=StandardPins();
    static List<string> StandardPins(){return new List<string>{"2"+ComboTag,"2全量检查","2Debug","2优化","2UI"};}
    struct EntryKey:IEquatable<EntryKey> {
        readonly string title,group,body,tags;
        readonly bool combo;
        public EntryKey(Entry e){title=e.Title??"";group=e.Group??"";body=e.Body??"";tags=e.Tags??"";combo=e.Combo;}
        public bool Equals(EntryKey o){return combo==o.combo&&title==o.title&&group==o.group&&body==o.body&&tags==o.tags;}
        public override bool Equals(object o){return o is EntryKey&&Equals((EntryKey)o);}
        public override int GetHashCode(){
            unchecked{int h=title.GetHashCode();h=h*31+group.GetHashCode();h=h*31+body.GetHashCode();h=h*31+tags.GetHashCode();return h*31+(combo?1:0);}
        }
    }
    static readonly DataContractJsonSerializer JsonCodec=new DataContractJsonSerializer(typeof(Library));
    public List<Entry> Items=new List<Entry>();
    public List<string> Recent=new List<string>(), Groups=new List<string>();
    public int X=-100000,Y,W=390,H=509,Hot=0;
    public bool Pin=false, AfterCopy=false, Hover=true, AutoEnter=false;
    public string Joiner="\r\n";
    public static Library Default() {
        var db=new Library(); string group="",tag="";
        db.AddGroup(DefaultGroup);
        var byTitle=new Dictionary<string,Entry>();
        var groupTag=new Dictionary<string,string>();
        using(var file=Assembly.GetExecutingAssembly().GetManifestResourceStream("phrases"))
        using(var zip=new DeflateStream(file,CompressionMode.Decompress))
        using(var r=new StreamReader(zip,Encoding.UTF8)) {
            string line;
            while((line=r.ReadLine())!=null) {
                line=line.Trim();
                if(line==""||line[0]=='#')continue;
                if(line[0]=='['){
                    var h=line.Trim('[',']').Split('|');
                    group=h[0];tag=h.Length>1?h[1]:"优化";
                    groupTag[group]=tag;
                    continue;
                }
                var a=line.Split('|'); bool combo=line[0]=='@';
                string name=combo?a[1]:a[0],kw=combo?a[0].Substring(1):group;
                string tags=combo?(a.Length>3?a[3]:groupTag[kw]):(a.Length>2?a[2]:tag);
                var e=new Entry{Title=name,Group=DefaultGroup,Keywords=kw,Tags=tags,Combo=combo,Id="builtin:"+name,
                    Body=combo?String.Join("\r\n",a[2].Split('+').Select(s=>byTitle[s].Body)):a[1]};
                db.Items.Add(e);
                byTitle[name]=e;
            }
        }
        return db;
    }
    public void Touch(string id){Recent.Remove(id);Recent.Insert(0,id);if(Recent.Count>40)Recent.RemoveRange(40,Recent.Count-40);}
    public void AddGroup(string g){if(!Groups.Contains(g))Groups.Add(g);}
    public string[] AllTags(){
        return Items.SelectMany(x=>x.Labels)
            .Where(t=>t!=ComboTag)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t=>t)
            .ToArray();
    }
    public void ReplaceTag(string from,string to){
        foreach(var e in Items){
            var labels=Entry.Split(e.Tags).Select(t=>String.Equals(t,from,StringComparison.OrdinalIgnoreCase)?to:t);
            e.Tags=String.Join(" ",labels.Where(t=>t.Length>0).Distinct(StringComparer.OrdinalIgnoreCase));
        }
        var seen1=new HashSet<string>();
        var seen2=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var next=new List<string>();
        foreach(var pin in Pins){
            if(pin==null||pin.Length<2)continue;
            if(pin[0]=='2'){
                string name=pin.Substring(1);
                if(String.Equals(name,from,StringComparison.OrdinalIgnoreCase)){
                    if(to.Length==0)continue;
                    name=to;
                }
                if(seen2.Add(name))next.Add("2"+name);
            }else if(seen1.Add(pin)){
                next.Add(pin);
            }
        }
        Pins=next;
    }
    public int RemoveGroup(string group,bool deleteItems){
        int removed=0;
        if(deleteItems){
            var ids=new HashSet<string>(Items.Where(x=>x.Group==group).Select(x=>x.Id));
            removed=Items.RemoveAll(x=>x.Group==group);
            if(ids.Count>0)Recent.RemoveAll(ids.Contains);
        }else{
            var moved=Items.Where(x=>x.Group==group).ToList();
            if(moved.Count>0){
                if(group=="未分类")return 0;
                AddGroup("未分类");
                foreach(var p in moved)p.Group="未分类";
            }
        }
        Groups.Remove(group);
        Pins.Remove("1"+group);
        return removed;
    }
    public int RemoveTag(string tag,bool deleteItems){
        int removed=0;
        if(deleteItems){
            var matched=Items.Where(x=>x.Labels.Contains(tag,StringComparer.OrdinalIgnoreCase)).ToList();
            if(matched.Count>0){
                var set=new HashSet<Entry>(matched);
                var ids=new HashSet<string>(matched.Select(x=>x.Id));
                removed=Items.RemoveAll(set.Contains);
                Recent.RemoveAll(ids.Contains);
            }
        }
        ReplaceTag(tag,"");
        return removed;
    }
    public IEnumerable<Entry> Filter(int tab,HashSet<string> groups,HashSet<string> tags,string search) {
        IEnumerable<Entry> list=Items;
        if(tab==2)list=list.Where(x=>x.Fav);
        else if(tab==3){
            var byId=new Dictionary<string,Entry>(Items.Count);
            foreach(var p in Items)if(!byId.ContainsKey(p.Id))byId[p.Id]=p;
            list=Recent.Select(id=>{Entry e;return byId.TryGetValue(id,out e)?e:null;}).Where(x=>x!=null);
        }
        else if(tab==4)list=list.Where(x=>x.Mine);
        var keys=Entry.Split(search);
        if(groups!=null&&groups.Count>0||tags!=null&&tags.Count>0)
            list=list.Where(p=>p.MatchFilters(groups,tags));
        return keys.Length==0?list:list.Where(p=>p.MatchKeys(keys));
    }
    public int Merge(Library other) {
        int n=0;
        foreach(string g in other.Groups) AddGroup(g);
        var existing=new HashSet<EntryKey>(Items.Select(x=>new EntryKey(x)));
        foreach(Entry p in other.Items) {
            if(!existing.Add(new EntryKey(p)))continue;
            Entry e=p.Clone();e.Id=Guid.NewGuid().ToString("N");e.Mine=true;Items.Add(e);n++;
        }
        return n;
    }
    public static Library Read(string path) {
        Library db;
        using(var s=File.OpenRead(path))db=(Library)JsonCodec.ReadObject(s);
        if(db==null||db.Version!=2||db.Items==null||db.Groups==null||db.Recent==null)throw new InvalidDataException("不是 Leitschm 词库。");
        if(db.Groups.Any(g=>String.IsNullOrWhiteSpace(g)))throw new InvalidDataException("分组名称为空。");
        db.Groups=db.Groups.Distinct().ToList();
        var ids=new HashSet<string>();
        foreach(var e in db.Items) {
            if(e==null||String.IsNullOrWhiteSpace(e.Title)||String.IsNullOrWhiteSpace(e.Id)||!ids.Add(e.Id)||String.IsNullOrWhiteSpace(e.Body)||String.IsNullOrWhiteSpace(e.Group))throw new InvalidDataException("提示词内容不完整或编号重复。");
            db.AddGroup(e.Group); e.Tags=e.Tags??"";e.Body=Entry.Lines(e.Body);
        }
        db.Recent=db.Recent.Where(id=>id!=null&&ids.Contains(id)).Distinct().Take(40).ToList();
        db.Pins=(db.Pins??StandardPins()).Where(x=>x!=null&&x.Length>1).Distinct().Take(10).ToList();
        if(db.Hot<0||db.Hot>3)db.Hot=0;
        if(db.Joiner==null)db.Joiner="\r\n";
        return db;
    }
    public void Save(string path,bool backup) {
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                JsonCodec.WriteObject(stream,this);stream.Flush(true);
            }
            if(File.Exists(path))File.Replace(tmp,path,backup?path+".bak":null);
            else File.Move(tmp,path);
        }finally{
            if(File.Exists(tmp)){try{File.Delete(tmp);}catch{}}
        }
    }
}
}
