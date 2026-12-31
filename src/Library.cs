using System;
using System.IO;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Collections.Generic;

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
        var raw=s.Split(Separators,StringSplitOptions.RemoveEmptyEntries);
        if(raw.Length==0)return Empty;
        if(raw.Length==1)return raw;
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list=new List<string>(raw.Length);
        for(int i=0;i<raw.Length;i++)if(seen.Add(raw[i]))list.Add(raw[i]);
        return list.Count==raw.Length?raw:list.ToArray();
    }
    internal static bool HasLabel(string[] labels,string tag){
        for(int i=0;i<labels.Length;i++)if(String.Equals(labels[i],tag,StringComparison.OrdinalIgnoreCase))return true;
        return false;
    }
    internal static string JoinTags(IEnumerable<string> tags){
        var sb=new StringBuilder();
        foreach(string t in tags){
            if(Library.IsReservedTag(t))continue;
            if(sb.Length>0)sb.Append(' ');
            sb.Append(t);
        }
        return sb.ToString();
    }
    public static string Lines(string s) {
        if(String.IsNullOrEmpty(s))return s;
        if(s.IndexOf('\n')<0&&s.IndexOf('\r')<0)return s;
        return s.Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n");
    }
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
            if(Combo&&(Has(Library.ComboTag,key)||Has("Combo",key)))continue;
            if(!Has(Body,key))return false;
        }
        return true;
    }
}
public class Library {
    public const string DefaultGroup="Default",ComboTag="组合";
    public static bool IsReservedTag(string tag){
        return tag==ComboTag||T.En&&String.Equals(tag,"Combo",StringComparison.OrdinalIgnoreCase);
    }
    public int Version=2;
    public List<string> Pins=StandardPins(false);
    static List<string> StandardPins(bool en){
        return en?new List<string>{"2"+ComboTag,"2Review","2Debug","2Optimize","2UI"}
                 :new List<string>{"2"+ComboTag,"2全量检查","2Debug","2优化","2UI"};
    }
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
    static readonly UTF8Encoding Utf8NoBom=new UTF8Encoding(false);
    static InvalidDataException BadJson(){return new InvalidDataException(T.S("JSON 格式无效。"));}
    sealed class JsonReader {
        readonly string s;
        int pos;
        public JsonReader(string text){s=text;if(s.Length>0&&s[0]=='\uFEFF')pos=1;}
        void Ws(){while(pos<s.Length&&s[pos]<=' '&&(s[pos]==' '||s[pos]=='\t'||s[pos]=='\r'||s[pos]=='\n'))pos++;}
        public char Peek(){Ws();return pos<s.Length?s[pos]:'\0';}
        public void Expect(char c){if(Peek()!=c)throw BadJson();pos++;}
        public bool AtEnd(){Ws();return pos==s.Length;}
        static bool IsIdent(char c){return c>='a'&&c<='z'||c>='A'&&c<='Z'||c>='0'&&c<='9'||c=='_';}
        bool MatchWord(string word){
            Ws();int end=pos+word.Length;
            if(end<=s.Length&&string.CompareOrdinal(s,pos,word,0,word.Length)==0&&(end==s.Length||!IsIdent(s[end]))){pos=end;return true;}
            return false;
        }
        public bool TryNull(){return MatchWord("null");}
        public bool ReadBool(){
            if(MatchWord("true"))return true;
            if(MatchWord("false"))return false;
            throw BadJson();
        }
        public int ReadInt(){
            Ws();int start=pos;
            if(pos<s.Length&&s[pos]=='-')pos++;
            int d=pos;while(pos<s.Length&&s[pos]>='0'&&s[pos]<='9')pos++;
            int v;
            if(pos==d||!int.TryParse(s.Substring(start,pos-start),NumberStyles.Integer,CultureInfo.InvariantCulture,out v))throw BadJson();
            return v;
        }
        static int Hex(char c){return c>='0'&&c<='9'?c-'0':c>='a'&&c<='f'?c-'a'+10:c>='A'&&c<='F'?c-'A'+10:-1;}
        public string ReadString(){
            if(TryNull())return null;
            Expect('"');int start=pos;
            while(pos<s.Length){
                char c=s[pos];
                if(c=='"'){int end=pos++;return s.Substring(start,end-start);}
                if(c=='\\')break;
                if(c<0x20)throw BadJson();
                pos++;
            }
            var sb=new StringBuilder(s,start,pos-start,Math.Max(16,pos-start+16));
            while(pos<s.Length){
                char c=s[pos++];
                if(c=='"')return sb.ToString();
                if(c=='\\'){
                    if(pos>=s.Length)throw BadJson();
                    char e=s[pos++];
                    if(e=='"'||e=='\\'||e=='/')sb.Append(e);
                    else if(e=='b')sb.Append('\b');
                    else if(e=='f')sb.Append('\f');
                    else if(e=='n')sb.Append('\n');
                    else if(e=='r')sb.Append('\r');
                    else if(e=='t')sb.Append('\t');
                    else if(e=='u'){
                        if(pos+4>s.Length)throw BadJson();
                        int code=0;
                        for(int i=0;i<4;i++){int d=Hex(s[pos++]);if(d<0)throw BadJson();code=(code<<4)|d;}
                        sb.Append((char)code);
                    }else throw BadJson();
                }else if(c<0x20)throw BadJson();
                else sb.Append(c);
            }
            throw BadJson();
        }
        public bool NextSep(ref bool first,char close){
            char next=Peek();
            if(first){first=false;if(next==close){pos++;return false;}return true;}
            if(next==','){pos++;return true;}
            if(next==close){pos++;return false;}
            throw BadJson();
        }
        public bool NextKey(ref bool first,out string key){
            if(!NextSep(ref first,'}')){key=null;return false;}
            if(Peek()!='"')throw BadJson();
            key=ReadString();Expect(':');return true;
        }
        public List<string> ReadStringList(){
            if(TryNull())return null;
            Expect('[');var list=new List<string>();bool first=true;
            while(NextSep(ref first,']'))list.Add(ReadString());
            return list;
        }
        void Digits(){int d=pos;while(pos<s.Length&&s[pos]>='0'&&s[pos]<='9')pos++;if(pos==d)throw BadJson();}
        public void SkipValue(int depth=0){
            if(depth>64)throw BadJson();
            char c=Peek();
            if(c=='"'){ReadString();return;}
            if(c=='{'){pos++;bool f=true;string k;while(NextKey(ref f,out k))SkipValue(depth+1);return;}
            if(c=='['){pos++;bool f=true;while(NextSep(ref f,']'))SkipValue(depth+1);return;}
            if(c=='t'||c=='f'){ReadBool();return;}
            if(TryNull())return;
            if(c=='-'||(c>='0'&&c<='9')){
                if(c=='-')pos++;
                Digits();
                if(pos<s.Length&&s[pos]=='.'){pos++;Digits();}
                if(pos<s.Length&&(s[pos]=='e'||s[pos]=='E')){pos++;if(pos<s.Length&&(s[pos]=='+'||s[pos]=='-'))pos++;Digits();}
                return;
            }
            throw BadJson();
        }
    }
    static Entry ReadEntry(JsonReader r){
        if(r.TryNull())return null;
        r.Expect('{');var e=new Entry();bool first=true;string key;
        while(r.NextKey(ref first,out key)){
            if(key=="Body")e.Body=r.ReadString();
            else if(key=="Combo")e.Combo=r.ReadBool();
            else if(key=="Fav")e.Fav=r.ReadBool();
            else if(key=="Group")e.Group=r.ReadString();
            else if(key=="Id")e.Id=r.ReadString();
            else if(key=="Keywords")e.Keywords=r.ReadString();
            else if(key=="Mine")e.Mine=r.ReadBool();
            else if(key=="Tags")e.Tags=r.ReadString();
            else if(key=="Title")e.Title=r.ReadString();
            else r.SkipValue();
        }
        return e;
    }
    static Library ParseJson(string text){
        var r=new JsonReader(text);
        if(r.TryNull()){if(!r.AtEnd())throw BadJson();return null;}
        r.Expect('{');
        var db=new Library{Version=0,Items=null,Groups=null,Recent=null,Pins=null,Joiner=null,Lang=null,Hover=false};
        bool first=true;string key;
        while(r.NextKey(ref first,out key)){
            if(key=="AfterCopy")db.AfterCopy=r.ReadBool();
            else if(key=="AutoEnter")db.AutoEnter=r.ReadBool();
            else if(key=="Groups")db.Groups=r.ReadStringList();
            else if(key=="H")db.H=r.ReadInt();
            else if(key=="Hot")db.Hot=r.ReadInt();
            else if(key=="Hover")db.Hover=r.ReadBool();
            else if(key=="Items"){
                if(r.TryNull())db.Items=null;
                else{r.Expect('[');var items=new List<Entry>();bool fi=true;while(r.NextSep(ref fi,']'))items.Add(ReadEntry(r));db.Items=items;}
            }
            else if(key=="Joiner")db.Joiner=r.ReadString();
            else if(key=="Lang")db.Lang=r.ReadString();
            else if(key=="Pin")db.Pin=r.ReadBool();
            else if(key=="Pins")db.Pins=r.ReadStringList();
            else if(key=="QuickH")db.QuickH=r.ReadInt();
            else if(key=="Recent")db.Recent=r.ReadStringList();
            else if(key=="Version")db.Version=r.ReadInt();
            else if(key=="W")db.W=r.ReadInt();
            else if(key=="X")db.X=r.ReadInt();
            else if(key=="Y")db.Y=r.ReadInt();
            else r.SkipValue();
        }
        if(!r.AtEnd())throw BadJson();
        return db;
    }
    static void WriteStr(TextWriter w,string s){
        if(s==null){w.Write("null");return;}
        w.Write('"');int run=0;
        for(int i=0;i<s.Length;i++){
            char c=s[i];
            if(c=='"'||c=='\\'||c<0x20){
                if(i>run)w.Write(s.Substring(run,i-run));
                if(c=='"')w.Write("\\\"");
                else if(c=='\\')w.Write("\\\\");
                else if(c=='\b')w.Write("\\b");
                else if(c=='\f')w.Write("\\f");
                else if(c=='\n')w.Write("\\n");
                else if(c=='\r')w.Write("\\r");
                else if(c=='\t')w.Write("\\t");
                else{w.Write("\\u");w.Write(((int)c).ToString("x4",CultureInfo.InvariantCulture));}
                run=i+1;
            }
        }
        if(run==0)w.Write(s);
        else if(run<s.Length)w.Write(s.Substring(run));
        w.Write('"');
    }
    static void K(TextWriter w,string key,bool comma=true){if(comma)w.Write(',');w.Write('"');w.Write(key);w.Write("\":");}
    static void F(TextWriter w,string key,bool v,bool comma=true){K(w,key,comma);w.Write(v?"true":"false");}
    static void F(TextWriter w,string key,int v){K(w,key);w.Write(v.ToString(CultureInfo.InvariantCulture));}
    static void F(TextWriter w,string key,string v,bool comma=true){K(w,key,comma);WriteStr(w,v);}
    static void F(TextWriter w,string key,List<string> list){
        K(w,key);
        if(list==null){w.Write("null");return;}
        w.Write('[');
        for(int i=0;i<list.Count;i++){if(i>0)w.Write(',');WriteStr(w,list[i]);}
        w.Write(']');
    }
    void WriteJson(TextWriter w,bool promptsOnly){
        w.Write('{');
        w.Write("\"Version\":");w.Write(Version.ToString(CultureInfo.InvariantCulture));
        if(!promptsOnly){
            F(w,"AfterCopy",AfterCopy);F(w,"AutoEnter",AutoEnter);F(w,"Groups",Groups);
            F(w,"H",H);F(w,"Hot",Hot);F(w,"Hover",Hover);
        }else w.Write(",\"Groups\":[],\"Recent\":[]"); // Read rebuilds groups from entries.
        K(w,"Items");w.Write('[');
        if(Items!=null){
            for(int i=0;i<Items.Count;i++){
                if(i>0)w.Write(',');
                var e=Items[i];
                if(e==null){w.Write("null");continue;}
                w.Write('{');
                F(w,"Body",e.Body,false);F(w,"Combo",e.Combo);if(!promptsOnly)F(w,"Fav",e.Fav);F(w,"Group",e.Group);
                F(w,"Id",promptsOnly?"p"+i.ToString(CultureInfo.InvariantCulture):e.Id);
                F(w,"Keywords",e.Keywords);if(!promptsOnly)F(w,"Mine",e.Mine);F(w,"Tags",e.Tags);F(w,"Title",e.Title);
                w.Write('}');
            }
        }
        w.Write(']');
        if(promptsOnly){w.Write('}');return;}
        F(w,"Joiner",Joiner);F(w,"Lang",Lang);F(w,"Pin",Pin);F(w,"Pins",Pins);F(w,"QuickH",QuickH);F(w,"Recent",Recent);
        F(w,"W",W);F(w,"X",X);F(w,"Y",Y);
        w.Write('}');
    }
    public List<Entry> Items=new List<Entry>();
    public List<string> Recent=new List<string>(), Groups=new List<string>();
    public int X=-100000,Y,W=390,H=509,Hot=0,QuickH=0;
    public bool Pin=false, AfterCopy=false, Hover=true, AutoEnter=false;
    public string Joiner="\r\n",Lang="zh";
    public static Library Default(bool? english=null) {
        bool en=english.HasValue?english.Value:T.En;
        var db=new Library{Lang=en?"en":"zh",Pins=StandardPins(en)}; string group="",tag="",level1=DefaultGroup;
        db.AddGroup(DefaultGroup);
        var byTitle=new Dictionary<string,Entry>();
        var groupTag=new Dictionary<string,string>();
        using(var file=Assembly.GetExecutingAssembly().GetManifestResourceStream(en?"phrases_en":"phrases"))
        using(var r=new StreamReader(file,Encoding.UTF8)) {
            string line;
            while((line=r.ReadLine())!=null) {
                line=line.Trim();
                if(line==""||line[0]=='#')continue;
                if(line[0]=='['){
                    var h=line.Trim('[',']').Split('|');
                    group=h[0];tag=h.Length>1?h[1]:(en?"Optimize":"优化");
                    level1=h.Length>2&&h[2].Length>0?h[2]:DefaultGroup;
                    db.AddGroup(level1);
                    groupTag[group]=tag;
                    continue;
                }
                var a=line.Split('|'); bool combo=line[0]=='@';
                string name=combo?a[1]:a[0],kw=combo?a[0].Substring(1):group;
                string tags=combo?(a.Length>3?a[3]:groupTag[kw]):(a.Length>2?a[2]:tag);
                string body=combo?"":a[1].Replace("\\n","\r\n");
                if(combo){
                    var parts=a[2].Split('+');var sb=new StringBuilder();
                    for(int i=0;i<parts.Length;i++){if(i>0)sb.Append("\r\n");sb.Append(byTitle[parts[i]].Body);}
                    body=sb.ToString();
                }
                var e=new Entry{Title=name,Group=combo?DefaultGroup:level1,Keywords=kw,Tags=tags,Combo=combo,Id="builtin:"+name,Body=body};
                db.Items.Add(e);
                byTitle[name]=e;
            }
        }
        return db;
    }
    public void Touch(string id){Recent.Remove(id);Recent.Insert(0,id);if(Recent.Count>40)Recent.RemoveRange(40,Recent.Count-40);}
    public void AddGroup(string g){if(!Groups.Contains(g))Groups.Add(g);}
    public string[] AllTags(){
        var set=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for(int i=0;i<Items.Count;i++){
            var labels=Items[i].Labels;
            for(int j=0;j<labels.Length;j++)if(labels[j]!=ComboTag)set.Add(labels[j]);
        }
        var res=new string[set.Count];
        set.CopyTo(res);
        Array.Sort(res);
        return res;
    }
    public void ReplaceTag(string from,string to){
        for(int idx=0;idx<Items.Count;idx++){
            var e=Items[idx];
            var parts=e.Labels;
            if(!Entry.HasLabel(parts,from))continue;
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sb=new StringBuilder();
            for(int i=0;i<parts.Length;i++){
                string t=String.Equals(parts[i],from,StringComparison.OrdinalIgnoreCase)?to:parts[i];
                if(t.Length>0&&seen.Add(t)){if(sb.Length>0)sb.Append(' ');sb.Append(t);}
            }
            e.Tags=sb.ToString();
        }
        var seen1=new HashSet<string>();
        var seen2=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var next=new List<string>(Pins.Count);
        for(int i=0;i<Pins.Count;i++){
            var pin=Pins[i];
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
    int RemoveMatching(string name,bool first){
        var ids=new HashSet<string>();
        int keep=0;
        for(int i=0;i<Items.Count;i++){
            var item=Items[i];
            if(first?item.Group==name:Entry.HasLabel(item.Labels,name))ids.Add(item.Id);
            else{
                if(keep!=i)Items[keep]=item;
                keep++;
            }
        }
        int removed=Items.Count-keep;
        if(removed>0){Items.RemoveRange(keep,removed);Recent.RemoveAll(ids.Contains);}
        return removed;
    }
    public int RemoveGroup(string group,bool deleteItems){
        int removed=0;
        if(deleteItems)removed=RemoveMatching(group,true);
        else{
            string fallback=T.S("未分类");
            bool moved=false;
            for(int i=0;i<Items.Count;i++){
                if(Items[i].Group!=group)continue;
                if(group==fallback)return 0;
                Items[i].Group=fallback;moved=true;
            }
            if(moved)AddGroup(fallback);
        }
        Groups.Remove(group);
        Pins.Remove("1"+group);
        return removed;
    }
    public int RemoveTag(string tag,bool deleteItems){
        int removed=deleteItems?RemoveMatching(tag,false):0;
        ReplaceTag(tag,"");
        return removed;
    }
    public List<Entry> Filter(int tab,HashSet<string> groups,HashSet<string> tags,string search) {
        var keys=Entry.Split(search);
        bool hasFilter=groups!=null&&groups.Count>0||tags!=null&&tags.Count>0;
        var result=new List<Entry>();
        if(tab==3){
            var byId=new Dictionary<string,Entry>(Items.Count);
            for(int i=0;i<Items.Count;i++){var p=Items[i];if(!byId.ContainsKey(p.Id))byId[p.Id]=p;}
            for(int i=0;i<Recent.Count;i++){
                Entry p;
                if(byId.TryGetValue(Recent[i],out p)&&(!hasFilter||p.MatchFilters(groups,tags))&&(keys.Length==0||p.MatchKeys(keys)))
                    result.Add(p);
            }
            return result;
        }
        for(int i=0;i<Items.Count;i++){
            var p=Items[i];
            if(tab==2&&!p.Fav||tab==4&&!p.Mine)continue;
            if(hasFilter&&!p.MatchFilters(groups,tags))continue;
            if(keys.Length>0&&!p.MatchKeys(keys))continue;
            result.Add(p);
        }
        return result;
    }
    public int Merge(Library other) {
        int n=0;
        for(int i=0;i<other.Groups.Count;i++)AddGroup(other.Groups[i]);
        var existing=new HashSet<EntryKey>();
        for(int i=0;i<Items.Count;i++)existing.Add(new EntryKey(Items[i]));
        for(int i=0;i<other.Items.Count;i++){
            Entry p=other.Items[i];
            if(!existing.Add(new EntryKey(p)))continue;
            Entry e=p.Clone();e.Id=Guid.NewGuid().ToString("N");e.Mine=true;Items.Add(e);n++;
        }
        return n;
    }
    public static Library Read(string path) {
        Library db=ParseJson(File.ReadAllText(path,Encoding.UTF8));
        if(db==null||db.Version!=2||db.Items==null||db.Groups==null||db.Recent==null)throw new InvalidDataException(T.S("不是 Leitschm 词库。"));
        var cleanGroups=new List<string>(db.Groups.Count);
        var seenGroups=new HashSet<string>();
        for(int i=0;i<db.Groups.Count;i++){
            string g=db.Groups[i];
            if(String.IsNullOrWhiteSpace(g))throw new InvalidDataException(T.S("分组名称为空。"));
            if(seenGroups.Add(g))cleanGroups.Add(g);
        }
        db.Groups=cleanGroups;
        var ids=new HashSet<string>();
        for(int i=0;i<db.Items.Count;i++){
            var e=db.Items[i];
            if(e==null||String.IsNullOrWhiteSpace(e.Title)||String.IsNullOrWhiteSpace(e.Id)||!ids.Add(e.Id)||String.IsNullOrWhiteSpace(e.Body)||String.IsNullOrWhiteSpace(e.Group))throw new InvalidDataException(T.S("提示词内容不完整或编号重复。"));
            db.AddGroup(e.Group); e.Tags=e.Tags??"";e.Body=Entry.Lines(e.Body);
        }
        var recent=new List<string>();
        var seenRecent=new HashSet<string>();
        for(int i=0;i<db.Recent.Count;i++){
            string id=db.Recent[i];
            if(id!=null&&ids.Contains(id)&&seenRecent.Add(id)&&recent.Count<40)recent.Add(id);
        }
        db.Recent=recent;
        db.Lang=String.Equals(db.Lang,"en",StringComparison.OrdinalIgnoreCase)?"en":"zh";
        var pins=new List<string>();
        var seenPins=new HashSet<string>();
        var srcPins=db.Pins??StandardPins(db.Lang=="en");
        for(int i=0;i<srcPins.Count;i++){
            string x=srcPins[i];
            if(x!=null&&x.Length>1&&seenPins.Add(x)&&pins.Count<10)pins.Add(x);
        }
        db.Pins=pins;
        if(db.Hot<0||db.Hot>3)db.Hot=0;
        if(db.QuickH<0)db.QuickH=0;
        if(db.Joiner==null)db.Joiner="\r\n";
        return db;
    }
    public void Save(string path,bool backup,bool promptsOnly=false) {
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new StreamWriter(stream,Utf8NoBom)){
                WriteJson(writer,promptsOnly);writer.Flush();stream.Flush(true);
            }
            if(File.Exists(path))File.Replace(tmp,path,backup?path+".bak":null);
            else File.Move(tmp,path);
        }finally{
            if(File.Exists(tmp)){try{File.Delete(tmp);}catch{}}
        }
    }
}
}
