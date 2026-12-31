using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

namespace Leitschm {
public partial class Window {
    // The row under the cursor can differ from the single entry in the preview.
    Entry shown;
    string original="";
    bool changed,loadingBody;
    // Only parked single-entry drafts live here. Settings and recent saves never write them.
    readonly Dictionary<Entry,string> drafts=new Dictionary<Entry,string>();

    string BodyOf(Entry p){
        if(p==shown&&changed)return preview.Text;
        string draft;
        return drafts.TryGetValue(p,out draft)?draft:p.Body;
    }
    string QuickTipOf(Entry p){
        string text=BodyOf(p);
        bool unsaved=text!=p.Body;
        const int maxChars=240,maxLines=8;
        int len=text.Length,lines=1,cut=len;
        for(int i=0;i<len;i++){
            if(i>=maxChars){cut=i;break;}
            if(text[i]=='\n'&&++lines>maxLines){cut=i>0&&text[i-1]=='\r'?i-1:i;break;}
        }
        string shownText=cut<len?text.Substring(0,cut).TrimEnd()+"…":text;
        return unsaved?T.S("[未保存] ")+shownText:shownText;
    }
    string JoinPicked(bool bodies){
        var sb=new StringBuilder();
        string sep=bodies?db.Joiner:" → ";
        for(int i=0;i<picked.Count;i++){
            if(i>0)sb.Append(sep);
            sb.Append(bodies?BodyOf(picked[i]):picked[i].Title);
        }
        return sb.ToString();
    }
    void UpdateDesc(){
        int n=picked.Count;
        if(n>0)desc.Text=T.F("已选 {0} 条　{1}",n,JoinPicked(false));
        else if(shown!=null){
            var sb=new StringBuilder();
            string sep=T.En?"  ":"　";
            if(shown.Combo){sb.Append(T.S(Library.ComboTag));sb.Append(sep);}
            sb.Append(shown.Group);sb.Append(sep);
            var labels=shown.Labels;
            for(int i=0;i<labels.Length;i++){if(i>0)sb.Append("  ");sb.Append('#');sb.Append(labels[i]);}
            desc.Text=sb.ToString();
        }else desc.Text="";
        LayoutBody();
    }
    void RefreshBody(){
        Entry previous=shown;
        if(shown!=null&&changed)drafts[shown]=preview.Text;
        int n=picked.Count;
        shown=n==0?Current:n==1?picked[0]:null;
        original=shown!=null?shown.Body:n>1?JoinPicked(true):"";
        string text;
        if(shown!=null&&drafts.TryGetValue(shown,out text))drafts.Remove(shown);
        else text=original;
        UpdateDesc();
        clear.Enabled=n>0||shown!=null;
        preview.ReadOnly=shown==null&&n==0;
        preview.TabStop=!preview.ReadOnly;
        loadingBody=true;
        try{
            if(preview.Text!=text)preview.Text=text;
            else if(previous!=shown)preview.ClearUndo();
        }finally{loadingBody=false;}
        changed=text!=original;
        UpdateActions();
    }
    void OnPreviewTextChanged(object o,EventArgs e){
        if(loadingBody)return;
        // Most keystrokes change the length. Avoid reading the entire text for those.
        bool modified=preview.TextLength!=original.Length||preview.Text!=original;
        if(modified!=changed){
            changed=modified;
            UpdateActions();
        }else UpdateEnabled();
    }
    void UpdateEnabled(){
        bool any=preview.TextLength>0;
        edit.Enabled=shown!=null&&(!changed||any);
        save.Enabled=picked.Count>=2&&any;
        copy.Enabled=any;
        // Disabling a focused button can move focus while another app is
        // being restored. SendText guards against re-entry instead.
        send.Enabled=any;
    }
    void UpdateActions(){
        bool saving=shown!=null&&changed;
        edit.Image=saving?ActionIcons.Save:ActionIcons.Edit;
        Act(edit,saving?T.S("保存"):T.S("编辑"),saving?T.S("保存正文  Ctrl+S"):T.S("编辑标题、标签和正文  F2"));
        restore.Visible=changed;
        desc.Width=(changed?restore.Left-U(4):preview.Right)-desc.Left;
        UpdateEnabled();
        NormalStatus();
    }
    void RestoreBody(){
        preview.Text=original;
        preview.Focus();
    }
    void ReviewDraft(){
        if(!changed&&drafts.Count>0){
            Entry first=null;
            foreach(var k in drafts.Keys){first=k;break;}
            picked.Clear();picked.Add(first);
            SelectionChanged(true);
            if(view==0)quick.Invalidate();else list.Invalidate();
        }
        preview.Focus();
    }
    void SaveBody(){
        if(shown==null||!changed)return;
        string text=preview.Text;
        if(String.IsNullOrWhiteSpace(text)){Say(T.S("正文不能为空"));preview.Focus();return;}
        var p=shown;bool mine=p.Mine,wasDirty=dirty;
        p.Body=text;p.Mine=true;
        if(!Persist()){p.Body=original;p.Mine=mine;dirty=wasDirty;return;}
        original=text;changed=false;
        UpdateActions();
        if(search.TextLength>0||view==4&&!mine)RefreshList(Current);
        Say(T.S("已保存"));
    }
    void ForgetDraft(Entry p){
        drafts.Remove(p);
        if(p==shown)changed=false;
    }
    void Edit(Entry p,bool combo){
        if(combo&&picked.Count<2)return;
        string defGroup=Group??(db.Groups.Count>0?db.Groups[0]:Library.DefaultGroup);
        var input=p==null?new Entry{Title="",Group=defGroup,
            Tags=Entry.JoinTags(secondFilters),Body=combo?preview.Text:"",Combo=combo}:p.Clone();
        if(p!=null)input.Body=BodyOf(p);
        using(var d=new Editor(input,db.Groups,AllTags)){
            if(OpenDialog(d)!=DialogResult.OK)return;
            var v=d.Value;int i=db.Items.IndexOf(p);
            bool wasDirty=dirty,newGroup=!db.Groups.Contains(v.Group);
            if(i>=0)db.Items[i]=v;else db.Items.Insert(0,v);
            db.AddGroup(v.Group);
            if(!Persist()){
                if(i>=0)db.Items[i]=p;else db.Items.RemoveAt(0);
                if(newGroup)db.Groups.Remove(v.Group);
                dirty=wasDirty;
                return;
            }
            if(i>=0)ForgetDraft(p);
            int j=picked.IndexOf(p);if(j>=0)picked[j]=v;
            if(combo)picked.Clear();
            if(i<0||!Results().Contains(v)){ResetFilters(false);Reload(false,v);}
            else Reload(true,v);
            if(j>=0)SelectionChanged(true);
        }
    }
    bool PruneDeletedEntries(){
        var alive=new HashSet<Entry>(db.Items);
        bool affected=false;
        if(shown!=null&&!alive.Contains(shown)){shown=null;changed=false;affected=true;}
        if(menuEntry!=null&&!alive.Contains(menuEntry))menuEntry=null;
        if(rowPicker==null&&rowPickerEntry!=null&&!alive.Contains(rowPickerEntry))rowPickerEntry=null;
        if(drafts.Count>0){
            List<Entry> dead=null;
            foreach(var k in drafts.Keys)if(!alive.Contains(k)){if(dead==null)dead=new List<Entry>();dead.Add(k);}
            if(dead!=null)for(int i=0;i<dead.Count;i++)drafts.Remove(dead[i]);
        }
        for(int i=picked.Count-1;i>=0;i--)if(!alive.Contains(picked[i])){picked.RemoveAt(i);affected=true;}
        return affected;
    }
    void Delete(Entry p){
        if(p!=null)DeleteEntries(new List<Entry>{p});
    }
    void DeletePicked(){
        if(picked.Count>0)DeleteEntries(new List<Entry>(picked));
    }
    void DeleteEntries(List<Entry> targets){
        if(targets.Count==0)return;
        string msg=targets.Count==1?T.F("删除「{0}」？",targets[0].Title):T.F("删除已选的 {0} 条提示词？",targets.Count);
        if(!Ask(msg))return;
        if(RemoveEntries(targets)&&targets.Count>1)Say(T.F("已删除 {0} 条",targets.Count));
    }
    bool RemoveEntries(IEnumerable<Entry> targets){
        var set=new HashSet<Entry>(targets);
        if(set.Count==0)return false;
        bool wasDirty=dirty;
        var oldItems=new List<Entry>(db.Items);
        var oldRecent=new List<string>(db.Recent);
        foreach(var p in set)db.Recent.Remove(p.Id);
        db.Items.RemoveAll(set.Contains);
        if(!Persist()){
            db.Items=oldItems;
            db.Recent=oldRecent;
            dirty=wasDirty;
            return false;
        }
        foreach(var p in set){
            ForgetDraft(p);
            if(menuEntry==p)menuEntry=null;
            if(rowPicker==null&&rowPickerEntry==p)rowPickerEntry=null;
        }
        bool removed=picked.RemoveAll(set.Contains)>0;
        Reload(true,null);
        if(removed)SelectionChanged(true);
        return true;
    }
}
}
