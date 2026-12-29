using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

namespace Leitschm {
class SmoothListBox:ListBox {
    public Func<Point,bool> OpenCell;
    protected override void WndProc(ref Message m){
        // Consume tag clicks before the native list changes its selection or copies a row.
        if((m.Msg==0x201||m.Msg==0x203)&&OpenCell!=null&&OpenCell(Window.LParamPoint(m.LParam)))return;
        if(m.Msg==0x0014&&DrawMode==DrawMode.OwnerDrawFixed){
            int used=Items.Count>0?Math.Max(0,(Items.Count-TopIndex)*ItemHeight):0;
            if(used<ClientSize.Height&&m.WParam!=IntPtr.Zero){
                using(var g=Graphics.FromHdc(m.WParam))
                    g.FillRectangle(Brushes.White,0,used,ClientSize.Width,ClientSize.Height-used);
            }
            m.Result=(IntPtr)1;
            return;
        }
        base.WndProc(ref m);
    }
}
public partial class Window:Classic {
    Library db;
    readonly List<Entry> picked=new List<Entry>();
    int view;
    bool busy;
    TextBox search,preview;
    ComboBox groups,tags;
    Button[] tabs=new Button[5];
    CheckBox pinned;
    Label status,desc,count;
    Button clear,save,edit,restore,copy,send,optionsButton;
    ListBox list;QuickPanel quick;
    ToolTip tips=new ToolTip{ShowAlways=true};
    Timer notice=new Timer{Interval=1150};
    // Native selection can change before WinForms synchronizes SelectedItems.
    Entry Current {
        get{
            if(view==0)return picked.LastOrDefault();
            int i=list.SelectedIndex;
            return i>=0&&i<list.Items.Count?(Entry)list.Items[i]:null;
        }
    }
    Entry StarTarget {get{return shown??Current;}}
    bool starLit;
    string Group {get{return groups.SelectedIndex>0?(string)groups.SelectedItem:null;}}
    string SelectedTag {get{return tags.SelectedIndex>0?(string)tags.SelectedItem:null;}}
    string[] allTags;
    string[] AllTags {get{return allTags??(allTags=db.AllTags());}}
    void InvalidateTags(){allTags=null;}
    public Window(Library data,bool test=false):base("Leitschm",390,520,true) {
        db=data; StartPosition=FormStartPosition.Manual;TopMost=db.Pin;
        MinimumSize=new Size(U(370),U(410));
        tips.SetToolTip(close,"收到托盘");tips.SetToolTip(mini,"收起  Esc");
        var hover=HoverSwitch();
        var add=Btn("",8,32,30,25,()=>Edit(null,false));tips.SetToolTip(add,"新增  Ctrl+N");
        add.Image=ActionIcons.New;add.AccessibleName="新增";
        var star=starButton=Btn("",41,32,30,25,()=>Favorite(StarTarget));
        star.AccessibleName="收藏";tips.SetToolTip(star,"收藏  Ctrl+D");
        star.Paint+=OnStarPaint;
        Btn("标签管理",77,32,80,25,Manage);
        optionsButton=Btn("选项 ▾",160,32,70,25,Options);
        pinned=Put(new CheckBox{Text="置顶",Checked=db.Pin},328,33,54,24);pinned.Anchor=AnchorStyles.Right|AnchorStyles.Top;
        pinned.CheckedChanged+=(o,e)=>{db.Pin=TopMost=pinned.Checked;Persist();};
        Lab("搜索",9,64,37,24);
        search=Put(new TextBox(),46,65,133,25);search.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        tips.SetToolTip(search,"Ctrl+F　多个关键词用空格隔开");
        var reset=Btn("×",181,64,22,24,ResetFilters);
        groups=Drop(207,65,87);tags=Drop(298,65,84);
        tips.SetToolTip(reset,"清除筛选");tips.SetToolTip(groups,"一级标签");tips.SetToolTip(tags,"二级标签");
        groups.DropDownWidth=U(155);tags.DropDownWidth=U(140);
        reset.Anchor=groups.Anchor=tags.Anchor=AnchorStyles.Right|AnchorStyles.Top;
        string[] names={"快捷","全部","收藏","最近","我的"};
        for(int i=0;i<5;i++){
            var tb=Put(new Button{Text=names[i],Tag=i,BackColor=Silver,UseVisualStyleBackColor=false,FlatStyle=FlatStyle.Standard,UseMnemonic=false},8+i*58,95,58,25);
            tb.Click+=OnTabClick;tabs[i]=tb;
        }
        count=Lab("",320,95,62,25);count.TextAlign=ContentAlignment.MiddleRight;count.Anchor=reset.Anchor;
        list=Put(new SmoothListBox{IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=U(24),BorderStyle=BorderStyle.Fixed3D,OpenCell=OpenTagCell},8,122,374,225);
        list.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
        list.VisibleChanged+=(o,e)=>{if(!list.Visible&&rowPicker!=null)rowPicker.Close();};
        quick=Put(new QuickPanel(),8,122,374,232);
        strip=Put(new Panel(),8,122,340,24);
        choose=Btn("…",354,122,27,23,EditPins);tips.SetToolTip(choose,"编辑常驻标签");
        SizeChanged+=(o,e)=>LayoutStrip();
        quick.Picked=picked.Contains;
        quick.SelectItem=(index,e)=>{
            if(index<0){if(picked.Count>=2)Popup(BuildPickedMenu(),quick,e.Location);return;}
            if(e.Button==MouseButtons.Left)Toggle(quick[index]);
            else if(e.Button==MouseButtons.Right)ItemMenu(quick,e.Location,quick[index]);
        };
        list.DrawItem+=PaintItem;
        list.SelectedIndexChanged+=(o,e)=>{if(!busy)SelectionChanged();};
        list.MouseDown+=ListMouse;
        list.MouseMove+=(o,e)=>list.Cursor=TagColumn(e.X)>0&&list.IndexFromPoint(e.Location)>=0?Cursors.Hand:Cursors.Default;
        list.MouseDoubleClick+=(o,e)=>ListDoubleClick(e);
        desc=Lab("",9,351,370,22);desc.Anchor=AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right;
        restore=Btn("还原",324,351,58,22,RestoreBody);restore.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
        tips.SetToolTip(restore,"放弃本次正文改动");
        preview=Put(new TextBox{Multiline=true,AcceptsReturn=true,MaxLength=1000000,ScrollBars=ScrollBars.Vertical},8,375,374,93);
        preview.Anchor=desc.Anchor;
        preview.TextChanged+=(o,e)=>BodyChanged();
        edit=Btn("",8,476,36,28,()=>{if(changed)SaveBody();else Edit(shown,false);});
        clear=Btn("",47,476,36,28,ClearSelection);
        clear.Image=ActionIcons.Clear;clear.AccessibleName="清空";tips.SetToolTip(clear,"清空选择");
        save=Btn("存为组合",86,476,82,28,()=>Edit(null,true));
        copy=Btn("",275,476,52,28,()=>CopyText());
        copy.Image=ActionIcons.Copy;copy.AccessibleName="复制";tips.SetToolTip(copy,"复制  Ctrl+Enter");
        send=Btn("",330,476,52,28,SendText);
        send.Image=ActionIcons.Send;UpdateSendTip();
        send.Anchor=copy.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
        new BackgroundClick(quick,quick.Pick);
        new BackgroundClick(list,e=>{
            if(OpenTagCell(e.Location))return;
            ListMouse(list,e);
            if(e.Clicks==2)ListDoubleClick(e);
        });
        foreach(Control b in tabs.Cast<Control>().Concat(new Control[]{send,clear,copy,reset,star,restore,pinned,mini,hover}))new BackgroundClick(b);
        clear.Anchor=edit.Anchor=save.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
        status=Lab("",171,476,101,28);status.Anchor=desc.Anchor;status.TextAlign=ContentAlignment.MiddleCenter;
        status.Click+=(o,e)=>{if(!notice.Enabled&&!changed&&drafts.Count>0)ReviewDraft();};
        notice.Tick+=(o,e)=>{notice.Stop();NormalStatus();};
        search.TextChanged+=(o,e)=>RefreshList(null,true);
        InitFilter(groups,firstFilters);InitFilter(tags,secondFilters);
        if(!test)StartShell();else Size=new Size(U(db.W),U(db.H));
        Reload(false,null,false);Tab(0);
        Shown+=(o,e)=>{if(ContainsFocus)search.Focus();};
    }
    void OnStarPaint(object o,PaintEventArgs e){Glyph.Draw(e.Graphics,starButton.ClientRectangle,true,starLit,false);}
    void OnTabClick(object o,EventArgs e){Tab((int)((Control)o).Tag);}
    void UpdateSendTip(){
        send.AccessibleName=db.AutoEnter?"发送":"写入";
        tips.SetToolTip(send,db.AutoEnter?"写入后按 Enter，已有草稿也可能一起发送":"写入刚才的输入框，不按回车");
    }
    void PaintItem(object sender,DrawItemEventArgs e){
        if(e.Index<0||e.Index>=list.Items.Count)return;
        var p=(Entry)list.Items[e.Index];
        var g=e.Graphics;var r=e.Bounds;bool focus=(e.State&DrawItemState.Selected)!=0;
        int mark=picked.IndexOf(p),sz=U(15);
        bool sel=picked.Count==0?focus:mark>=0;
        g.FillRectangle(sel?Brushes.Navy:Brushes.White,r);
        var check=new Rectangle(U(4),r.Y+(r.Height-sz)/2,sz,sz);
        g.FillRectangle(Brushes.White,check);Frame(g,check,true);
        const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
        if(mark>=0){
            if(mark>=9)g.FillRectangle(Brushes.White,U(1),r.Y+U(2),U(22),r.Height-U(4));
            TextRenderer.DrawText(g,(mark+1).ToString(),Ui,new Rectangle(U(1),r.Y,U(22),r.Height),Navy,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        }
        int x=U(25);
        if(p.Combo){
            g.DrawRectangle(sel?Pens.White:Pens.Navy,x,r.Y+U(5),U(9),U(10));
            g.FillRectangle(sel?Brushes.Navy:Brushes.White,x+U(3),r.Y+U(8),U(10),U(11));
            g.DrawRectangle(sel?Pens.White:Pens.Navy,x+U(3),r.Y+U(8),U(9),U(10));x+=U(17);
        }
        int end=view==1?ColumnLeft(1):r.Width-U(114);
        TextRenderer.DrawText(g,p.Title,Ui,new Rectangle(x,r.Y,end-x,r.Height),sel?Color.White:Color.Black,flags);
        if(view==1){
            DrawTagCell(g,r,1,p.Group,sel);
            DrawTagCell(g,r,2,p.Labels.Length==0?"二级标签":p.Tags,sel);
        }else TextRenderer.DrawText(g,p.Group==Library.DefaultGroup?p.Tags:p.Group,Ui,new Rectangle(r.Width-U(113),r.Y,U(84),r.Height),sel?Color.White:Color.DimGray,flags|TextFormatFlags.Right);
        Glyph.Draw(g,new Rectangle(r.Width-U(24),r.Y,U(22),r.Height),true,p.Fav,sel);
        if(focus&&picked.Count>0&&list.Focused)ControlPaint.DrawFocusRectangle(g,r);
    }
    void NormalStatus(){
        notice.Stop();
        bool review=!changed&&drafts.Count>0;
        status.Cursor=review?Cursors.Hand:Cursors.Default;
        tips.SetToolTip(status,review?"继续编辑草稿":null);
        if(review)status.Text=drafts.Count+" 条未保存";
        else status.Text=db.Hot!=3&&tray!=null&&!registered?"快捷键不可用":"";
    }
    void Say(string s){notice.Stop();status.Cursor=Cursors.Default;tips.SetToolTip(status,null);status.Text=s;notice.Start();}
    void ItemMenu(Control owner,Point where,Entry p){
        if(p==null)return;
        Popup(BuildItemMenu(p),owner,where);
    }
    ContextMenu BuildItemMenu(Entry p){
        var m=new ContextMenu();
        m.MenuItems.Add("复制这一条",(s,a)=>CopyText(p));
        if(view==0)m.MenuItems.Add(picked.Contains(p)?"取消选中":"选中",(s,a)=>Toggle(p));
        if(picked.Count>=2)
            m.MenuItems.Add("合并已选 "+picked.Count+" 条并另存…",(s,a)=>Edit(null,true)).Enabled=save.Enabled;
        m.MenuItems.Add(p.Fav?"取消收藏":"收藏",(s,a)=>Favorite(p));
        m.MenuItems.Add("-");
        m.MenuItems.Add("编辑…",(s,a)=>Edit(p,false));
        m.MenuItems.Add("另存副本…",(s,a)=>{var v=p.Clone();v.Id=null;v.Fav=false;v.Body=BodyOf(p);Edit(v,false);});
        m.MenuItems.Add(picked.Count>=2?"删除这一条…":"删除…",(s,a)=>Delete(p));
        if(picked.Count>=2)
            m.MenuItems.Add("删除已选 "+picked.Count+" 条…",(s,a)=>DeletePicked());
        return m;
    }
    ContextMenu BuildPickedMenu(){
        var m=new ContextMenu();
        m.MenuItems.Add("合并已选 "+picked.Count+" 条并另存…",(s,a)=>Edit(null,true)).Enabled=save.Enabled;
        m.MenuItems.Add("删除已选 "+picked.Count+" 条…",(s,a)=>DeletePicked());
        m.MenuItems.Add("-");
        m.MenuItems.Add("清空选择",(s,a)=>ClearSelection());
        return m;
    }
    void ListMouse(object o,MouseEventArgs e){
        int index=list.IndexFromPoint(e.Location);
        if(index<0||index>=list.Items.Count){
            if(e.Button==MouseButtons.Right&&picked.Count>=2)Popup(BuildPickedMenu(),list,e.Location);
            return;
        }
        var p=(Entry)list.Items[index];
        list.SelectedIndex=index;
        if(e.Button==MouseButtons.Right){ItemMenu(list,e.Location,p);return;}
        if(e.Button!=MouseButtons.Left)return;
        if(e.X<U(26))Toggle(p);
        else if(e.X>=list.ClientSize.Width-U(26))Favorite(p);
    }
    void ListDoubleClick(MouseEventArgs e){
        if(e.Button==MouseButtons.Left&&e.X>=U(26)&&e.X<list.ClientSize.Width-U(26)&&TagColumn(e.X)==0&&list.IndexFromPoint(e.Location)>=0)
            CopyText(Current);
    }
    void RefreshList(Entry select,bool searching=false){
        if(busy)return;
        if(!searching)StyleStrip();
        var items=Results().ToArray();
        if(view==0)quick.FillItems(items);
        else{
            busy=true;list.BeginUpdate();
            try{
                list.Items.Clear();list.Items.AddRange(items);
                if(select!=null)list.SelectedIndex=Array.IndexOf(items,select);
            }finally{list.EndUpdate();busy=false;}
        }
        count.Text=items.Length+" 条";
        // A search with no selection doesn't need to rebuild the empty editor.
        if(searching&&picked.Count==0&&shown==null)return;
        SelectionChanged();
    }
    void SelectionChanged(bool picksChanged=false){
        if(picksChanged||picked.Count==0)RefreshBody();
        UpdateStar();
    }
    void UpdateStar(){
        var p=StarTarget;
        starLit=p!=null&&p.Fav;
        starButton.Enabled=p!=null;starButton.Invalidate();
    }
    void Reload(bool keepFilters,Entry current,bool refresh=true){
        busy=true;InvalidateTags();
        groups.Items.Clear();tags.Items.Clear();
        groups.Items.Add("所有");groups.Items.AddRange(db.Groups.ToArray());
        tags.Items.Add("所有");tags.Items.Add(Library.ComboTag);tags.Items.AddRange(AllTags);
        if(!keepFilters){firstFilters.Clear();secondFilters.Clear();}
        SyncBox(groups,firstFilters,false);SyncBox(tags,secondFilters,true);
        busy=false;quick.ResetWidths();RebuildStrip();
        if(refresh)RefreshList(current);
    }
    void LayoutBody(){
        desc.Visible=desc.Text.Length>0;
        desc.Top=list.Bottom+U(4)+(view==0?U(25):0);
        restore.Top=desc.Top;
        int top=desc.Text.Length>0?desc.Bottom+U(2):desc.Top;
        preview.SetBounds(preview.Left,top,preview.Width,edit.Top-U(8)-top);
    }
    void Tab(int i,bool refresh=true){
        view=i;strip.Visible=choose.Visible=quick.Visible=i==0;LayoutStrip();list.Visible=i!=0;
        LayoutBody();
        NormalStatus();
        for(int j=0;j<5;j++){tabs[j].FlatStyle=j==i?FlatStyle.Popup:FlatStyle.Standard;tabs[j].BackColor=j==i?Color.FromArgb(232,232,232):Silver;tabs[j].ForeColor=j==i?Navy:Color.Black;}
        if(refresh)RefreshList(null);
    }
    void ResetFilters(){ResetFilters(true);}
    void ResetFilters(bool refresh){
        busy=true;firstFilters.Clear();secondFilters.Clear();search.Clear();groups.SelectedIndex=tags.SelectedIndex=0;busy=false;
        Tab(view==0?0:1,refresh);
    }
    void ClearSelection(){
        picked.Clear();
        if(view!=0)list.ClearSelected();
        SelectionChanged(true);
        if(view==0)quick.Invalidate();else list.Invalidate();
    }
    void Toggle(Entry p){
        if(p==null)return;
        if(!picked.Remove(p))picked.Add(p);
        else if(view!=0&&picked.Count==0)list.ClearSelected();
        SelectionChanged(true);
        if(view==0)quick.InvalidateItem(p);else list.Invalidate();
    }
    void Favorite(Entry p){
        if(p==null)return;
        bool wasDirty=dirty;
        p.Fav=!p.Fav;
        if(!Persist()){p.Fav=!p.Fav;dirty=wasDirty;return;}
        UpdateStar();
        if(view==2)RefreshList(null);
        else if(list.Visible){
            int index=list.Items.IndexOf(p);
            if(index>=0)list.Invalidate(list.GetItemRectangle(index));
        }
    }
    struct EntryMeta {
        public readonly Entry Entry;
        public readonly string Group,Tags;
        public EntryMeta(Entry entry){Entry=entry;Group=entry.Group;Tags=entry.Tags;}
    }
    bool CommitManage(Func<bool> mutate){
        bool wasDirty=dirty;
        var oldItems=new List<Entry>(db.Items);
        var oldMeta=db.Items.Select(x=>new EntryMeta(x)).ToList();
        var oldGroups=new List<string>(db.Groups);
        var oldRecent=new List<string>(db.Recent);
        var oldPins=new List<string>(db.Pins);
        if(!mutate())return false;
        if(!Persist()){
            db.Items=oldItems;
            for(int i=0;i<oldMeta.Count;i++){oldMeta[i].Entry.Group=oldMeta[i].Group;oldMeta[i].Entry.Tags=oldMeta[i].Tags;}
            db.Groups=oldGroups;
            db.Recent=oldRecent;
            db.Pins=oldPins;
            dirty=wasDirty;
            return false;
        }
        bool pruned=PruneDeletedEntries();
        Reload(false,Current);
        if(pruned)SelectionChanged(true);
        else NormalStatus();
        return true;
    }
    void Manage(){
        using(var d=new GroupsDialog(db))
            CommitManage(()=>{OpenDialog(d);return d.Changed;});
    }
    void CopyText(Entry one=null){
        string s=one==null?preview.Text:BodyOf(one);
        if(String.IsNullOrWhiteSpace(s))return;
        try {Clipboard.SetDataObject(s,true,5,40);}
        catch(Exception){Say("剪贴板忙");return;}
        RecordUse(one);
        Say("已复制");
        if(db.AfterCopy&&!db.Pin)Collapse();
    }
    void RecordUse(Entry one){
        if(one!=null||shown!=null)db.Touch((one??shown).Id);
        else for(int i=picked.Count-1;i>=0;i--)db.Touch(picked[i].Id);
        if(view==3)RefreshList(Current);
        ScheduleSave();
    }
    protected override bool ProcessCmdKey(ref Message m,Keys key){
        if((tags.DroppedDown||groups.DroppedDown)&&(key==Keys.Escape||key==Keys.Enter))return base.ProcessCmdKey(ref m,key);
        switch(key){
            case Keys.Escape:Collapse();return true;
            case Keys.Control|Keys.F:search.Focus();search.SelectAll();return true;
            case Keys.Control|Keys.N:Edit(null,false);return true;
            case Keys.Control|Keys.D:Favorite(StarTarget);return true;
            case Keys.F2:if(shown!=null)Edit(shown,false);return true;
            case Keys.F3:case Keys.F4:
                if(view==1&&list.Focused&&Current!=null){ShowTagPicker(list.SelectedIndex,key==Keys.F3?1:2);return true;}break;
            case Keys.Control|Keys.S:if(save.Enabled)Edit(null,true);else SaveBody();return true;
            case Keys.Control|Keys.Enter:
            case Keys.Enter:
                if(key==Keys.Enter&&!list.Focused&&!search.Focused)break;
                if(key==Keys.Enter&&view!=0&&picked.Count==0&&Current==null&&list.Items.Count>0)list.SelectedIndex=0;
                CopyText();return true;
            case Keys.Space:if(list.Focused){Toggle(Current);return true;}break;
            case Keys.Delete:
                if(search.Focused||preview.Focused||groups.Focused||tags.Focused)break;
                if(picked.Count>=2){DeletePicked();return true;}
                if(list.Focused||quick.Focused){Delete(picked.Count==1?picked[0]:Current);return true;}
                break;
            case Keys.Up:case Keys.Down:
                if(search.Focused&&list.Visible&&list.Items.Count>0){
                    list.SelectedIndex=Clamp(list.SelectedIndex+(key==Keys.Up?-1:1),0,list.Items.Count-1);return true;
                }break;
        }
        return base.ProcessCmdKey(ref m,key);
    }
    protected override void Dispose(bool disposing){
        if(disposing){closing=true;ClearPendingClipboardRestore();StopTargetTracking();Watch();tips.Dispose();notice.Dispose();delay.Dispose();idleTrim.Dispose();fallback.Dispose();}
        base.Dispose(disposing);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);ControlPaint.DrawSizeGrip(e.Graphics,Silver,Width-U(17),Height-U(17),U(14),U(14));
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21)RememberTarget(GetForegroundWindow()); // WM_MOUSEACTIVATE
        if(m.Msg==6)OnActivation(m.WParam,m.LParam); // WM_ACTIVATE
        if(m.Msg==0xff&&listening)ReadMouse(m.LParam);
        if(m.Msg==0x312){ToggleWindow();return;}
        if(m.Msg==WakeMessage&&WakeMessage!=0){OpenPanel();return;}
        base.WndProc(ref m);
        if(m.Msg==0x84&&m.Result==(IntPtr)1){
            var pt=PointToClient(Cursor.Position);
            if(pt.X>=Width-U(19)&&pt.Y>=Height-U(19))m.Result=(IntPtr)17;
        }
    }
}
}
