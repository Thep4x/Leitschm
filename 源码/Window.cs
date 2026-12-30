using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Leitschm {
class SmoothListBox:ListBox {
    const int WM_ERASEBKGND=0x0014,WM_LBUTTONDOWN=0x0201,WM_LBUTTONDBLCLK=0x0203;
    public Func<Point,bool> OpenCell;
    protected override void WndProc(ref Message m){
        // Consume tag clicks before the native list changes its selection or copies a row.
        if((m.Msg==WM_LBUTTONDOWN||m.Msg==WM_LBUTTONDBLCLK)&&OpenCell!=null&&OpenCell(Window.LParamPoint(m.LParam)))return;
        if(m.Msg==WM_ERASEBKGND&&DrawMode==DrawMode.OwnerDrawFixed){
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
    ListBox list;QuickPanel quick;QuickSplitter quickSplit;
    int splitStartY,splitStartTop,splitBeforeH;
    ToolTip tips=new ToolTip{ShowAlways=true};
    Timer notice=new Timer{Interval=1150};
    // Native selection can change before WinForms synchronizes SelectedItems.
    Entry Current {
        get{
            if(view==0)return picked.Count>0?picked[picked.Count-1]:null;
            int i=list.SelectedIndex;
            return i>=0&&i<list.Items.Count?(Entry)list.Items[i]:null;
        }
    }
    Entry StarTarget {get{return shown??Current;}}
    bool starLit;
    string Group {get{return groups.SelectedIndex>0?(string)groups.SelectedItem:null;}}
#if CHECK
    string SelectedTag {get{return tags.SelectedIndex>0?(string)tags.SelectedItem:null;}}
#endif
    string[] allTags;
    string[] AllTags {get{return allTags??(allTags=db.AllTags());}}
    void InvalidateTags(){allTags=null;}
    enum Cmd {
        Add,Star,Manage,Options,Reset,Pins,Restore,Edit,Clear,SaveCombo,Copy,Send,
        Open,Collapse,Quit,Import,Export,
        MenuCopy,MenuToggle,MenuFav,MenuEdit,MenuClone,MenuDelete,DeletePicked
    }
    EventHandler cmdHandler;
    Entry menuEntry;
    Button CmdBtn(string s,int x,int y,int w,int h,Cmd cmd){
        var b=Btn(s,x,y,w,h,cmdHandler);b.Tag=cmd;return b;
    }
    MenuItem CmdMenu(string s,Cmd cmd){return new MenuItem(s,cmdHandler){Tag=cmd};}
    void OnCmd(object s,EventArgs e){
        var c=s as Control;
        switch((Cmd)(c!=null?c.Tag:((MenuItem)s).Tag)){
            case Cmd.Add:Edit(null,false);break;
            case Cmd.Star:Favorite(StarTarget);break;
            case Cmd.Manage:Manage();break;
            case Cmd.Options:ShowOptions();break;
            case Cmd.Reset:ResetFilters();break;
            case Cmd.Pins:EditPins();break;
            case Cmd.Restore:RestoreBody();break;
            case Cmd.Edit:if(changed)SaveBody();else Edit(shown,false);break;
            case Cmd.Clear:ClearSelection();break;
            case Cmd.SaveCombo:Edit(null,true);break;
            case Cmd.Copy:CopyText();break;
            case Cmd.Send:SendText();break;
            case Cmd.Open:OpenPanel();break;
            case Cmd.Collapse:Collapse();break;
            case Cmd.Quit:Quit();break;
            case Cmd.Import:Transfer(false);break;
            case Cmd.Export:Transfer(true);break;
            case Cmd.MenuCopy:if(menuEntry!=null)CopyText(menuEntry);break;
            case Cmd.MenuToggle:Toggle(menuEntry);break;
            case Cmd.MenuFav:Favorite(menuEntry);break;
            case Cmd.MenuEdit:Edit(menuEntry,false);break;
            case Cmd.MenuClone:if(menuEntry!=null){var v=menuEntry.Clone();v.Id=null;v.Fav=false;v.Body=BodyOf(menuEntry);Edit(v,false);}break;
            case Cmd.MenuDelete:Delete(menuEntry);break;
            case Cmd.DeletePicked:DeletePicked();break;
        }
    }
    public Window(Library data,bool test=false):base("Leitschm",390,520,true) {
        db=data; cmdHandler=OnCmd; StartPosition=FormStartPosition.Manual;TopMost=db.Pin;
        MinimumSize=new Size(U(370),U(410));
        tips.SetToolTip(close,"收到托盘");tips.SetToolTip(mini,"收起  Esc");
        var hover=HoverSwitch();
        var add=CmdBtn("",8,32,30,25,Cmd.Add);tips.SetToolTip(add,"新增  Ctrl+N");
        add.Image=ActionIcons.New;add.AccessibleName="新增";
        var star=starButton=CmdBtn("",41,32,30,25,Cmd.Star);
        star.AccessibleName="收藏";tips.SetToolTip(star,"收藏  Ctrl+D");
        star.Paint+=OnStarPaint;
        CmdBtn("标签管理",77,32,80,25,Cmd.Manage);
        optionsButton=CmdBtn("选项 ▾",160,32,70,25,Cmd.Options);
        pinned=Put(new CheckBox{Text="置顶",Checked=db.Pin},328,33,54,24);pinned.Anchor=AnchorStyles.Right|AnchorStyles.Top;
        pinned.CheckedChanged+=OnPinnedChanged;
        Lab("搜索",9,64,37,24);
        search=Put(new TextBox(),46,65,133,25);search.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        tips.SetToolTip(search,"Ctrl+F　多个关键词用空格隔开");
        var reset=CmdBtn("×",181,64,22,24,Cmd.Reset);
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
        list.VisibleChanged+=OnListVisibleChanged;
        quick=Put(new QuickPanel(),8,122,374,232);
        quickSplit=Put(new QuickSplitter(),8,370,374,6);
        quickSplit.MouseDown+=OnSplitDown;
        quickSplit.MouseMove+=OnSplitMove;
        quickSplit.MouseUp+=OnSplitUp;
        quickSplit.MouseCaptureChanged+=OnSplitCaptureChanged;
        quickSplit.MouseDoubleClick+=OnSplitDoubleClick;
        tips.SetToolTip(quickSplit,"拖动调整正文区高度（双击恢复默认）");
        strip=Put(new Panel(),8,122,340,24);
        choose=CmdBtn("…",354,122,27,23,Cmd.Pins);tips.SetToolTip(choose,"编辑常驻标签");
        SizeChanged+=OnWindowSizeChanged;
        quick.Picked=picked.Contains;
        quick.TipText=QuickTipOf;
        quick.SelectItem=OnQuickSelect;
        list.DrawItem+=PaintItem;
        list.SelectedIndexChanged+=OnListSelectedIndexChanged;
        list.MouseDown+=ListMouse;
        list.MouseMove+=OnListMouseMove;
        list.MouseDoubleClick+=ListDoubleClick;
        desc=Lab("",9,351,370,22);desc.Anchor=AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right;
        restore=CmdBtn("还原",324,351,58,22,Cmd.Restore);restore.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
        tips.SetToolTip(restore,"放弃本次正文改动");
        preview=Put(new TextBox{Multiline=true,AcceptsReturn=true,MaxLength=1000000,ScrollBars=ScrollBars.Vertical},8,375,374,93);
        preview.Anchor=desc.Anchor;
        preview.TextChanged+=OnPreviewTextChanged;
        edit=CmdBtn("",8,476,36,28,Cmd.Edit);
        clear=CmdBtn("",47,476,36,28,Cmd.Clear);
        clear.Image=ActionIcons.Clear;clear.AccessibleName="清空";tips.SetToolTip(clear,"清空选择");
        save=CmdBtn("存为组合",86,476,82,28,Cmd.SaveCombo);
        copy=CmdBtn("",275,476,52,28,Cmd.Copy);
        copy.Image=ActionIcons.Copy;copy.AccessibleName="复制";tips.SetToolTip(copy,"复制  Ctrl+Enter");
        send=CmdBtn("",330,476,52,28,Cmd.Send);
        send.Image=ActionIcons.Send;UpdateSendTip();
        send.Anchor=copy.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
        new BackgroundClick(quick,quick.Pick);
        new BackgroundClick(list,OnBackgroundListClick);
        for(int i=0;i<tabs.Length;i++)new BackgroundClick(tabs[i]);
        Control[] bgControls={send,clear,copy,reset,star,restore,pinned,mini,hover};
        for(int i=0;i<bgControls.Length;i++)new BackgroundClick(bgControls[i]);
        clear.Anchor=edit.Anchor=save.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
        status=Lab("",171,476,101,28);status.Anchor=desc.Anchor;status.TextAlign=ContentAlignment.MiddleCenter;
        status.Click+=OnStatusClick;
        notice.Tick+=OnNoticeTick;
        search.TextChanged+=OnSearchTextChanged;
        InitFilter(groups,firstFilters);InitFilter(tags,secondFilters);
        sendTimer.Tick+=OnSendTick;
        restoreTimer.Tick+=OnRestoreTimerTick;
        if(!test)StartShell();else Size=new Size(U(db.W),U(db.H));
        Reload(false,null,false);Tab(0);
        Shown+=OnWindowShownFocus;
    }
    void OnPinnedChanged(object o,EventArgs e){db.Pin=TopMost=pinned.Checked;ScheduleSave();}
    void OnListVisibleChanged(object o,EventArgs e){if(!list.Visible&&rowPicker!=null)rowPicker.Close();}
    void OnWindowSizeChanged(object o,EventArgs e){LayoutStrip();}
    void OnQuickSelect(int index,MouseEventArgs e){
        if(index<0){if(picked.Count>=2)Popup(BuildPickedMenu(),quick,e.Location);return;}
        if(e.Button==MouseButtons.Left)Toggle(quick[index]);
        else if(e.Button==MouseButtons.Right)ItemMenu(quick,e.Location,quick[index]);
    }
    void OnListSelectedIndexChanged(object o,EventArgs e){if(!busy)SelectionChanged();}
    void OnListMouseMove(object o,MouseEventArgs e){
        bool hand=list.IndexFromPoint(e.Location)>=0&&(e.X<U(26)||e.X>=list.ClientSize.Width-U(26)||TagColumn(e.X)>0);
        var cur=hand?Cursors.Hand:Cursors.Default;
        if(list.Cursor!=cur)list.Cursor=cur;
    }
    void OnBackgroundListClick(MouseEventArgs e){
        if(OpenTagCell(e.Location))return;
        ListMouse(list,e);
        if(e.Clicks==2)ListDoubleClick(list,e);
    }
    void OnStatusClick(object o,EventArgs e){if(!notice.Enabled&&!changed&&drafts.Count>0)ReviewDraft();}
    void OnNoticeTick(object o,EventArgs e){notice.Stop();NormalStatus();}
    void OnSearchTextChanged(object o,EventArgs e){RefreshList(null,true);}
    void OnWindowShownFocus(object o,EventArgs e){if(ContainsFocus)search.Focus();}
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
        menuEntry=p;
        var m=new ContextMenu();
        m.MenuItems.Add(CmdMenu("复制这一条",Cmd.MenuCopy));
        if(view==0)m.MenuItems.Add(CmdMenu(picked.Contains(p)?"取消选中":"选中",Cmd.MenuToggle));
        if(picked.Count>=2){
            var merge=CmdMenu("合并已选 "+picked.Count+" 条并另存…",Cmd.SaveCombo);
            merge.Enabled=save.Enabled;m.MenuItems.Add(merge);
        }
        m.MenuItems.Add(CmdMenu(p.Fav?"取消收藏":"收藏",Cmd.MenuFav));
        m.MenuItems.Add("-");
        m.MenuItems.Add(CmdMenu("编辑…",Cmd.MenuEdit));
        m.MenuItems.Add(CmdMenu("另存副本…",Cmd.MenuClone));
        m.MenuItems.Add(CmdMenu(picked.Count>=2?"删除这一条…":"删除…",Cmd.MenuDelete));
        if(picked.Count>=2)
            m.MenuItems.Add(CmdMenu("删除已选 "+picked.Count+" 条…",Cmd.DeletePicked));
        return m;
    }
    ContextMenu BuildPickedMenu(){
        var m=new ContextMenu();
        var merge=CmdMenu("合并已选 "+picked.Count+" 条并另存…",Cmd.SaveCombo);
        merge.Enabled=save.Enabled;m.MenuItems.Add(merge);
        m.MenuItems.Add(CmdMenu("删除已选 "+picked.Count+" 条…",Cmd.DeletePicked));
        m.MenuItems.Add("-");
        m.MenuItems.Add(CmdMenu("清空选择",Cmd.Clear));
        return m;
    }
    void ListMouse(object o,MouseEventArgs e){
        int index=list.IndexFromPoint(e.Location);
        if(index<0||index>=list.Items.Count){
            if(e.Button==MouseButtons.Right&&picked.Count>=2)Popup(BuildPickedMenu(),list,e.Location);
            return;
        }
        var p=(Entry)list.Items[index];
        if(e.Button==MouseButtons.Left&&e.X<U(26)){
            busy=true;try{list.SelectedIndex=index;}finally{busy=false;}
            Toggle(p);
            return;
        }
        list.SelectedIndex=index;
        if(e.Button==MouseButtons.Right){ItemMenu(list,e.Location,p);return;}
        if(e.Button==MouseButtons.Left&&e.X>=list.ClientSize.Width-U(26))Favorite(p);
    }
    void ListDoubleClick(object o,MouseEventArgs e){
        if(e.Button==MouseButtons.Left&&e.X>=U(26)&&e.X<list.ClientSize.Width-U(26)&&TagColumn(e.X)==0&&list.IndexFromPoint(e.Location)>=0)
            CopyText(Current);
    }
    bool SameRows(Entry[] items){
        if(list.Items.Count!=items.Length)return false;
        for(int i=0;i<items.Length;i++)if(list.Items[i]!=items[i])return false;
        return true;
    }
    void RefreshList(Entry select,bool searching=false){
        if(busy)return;
        if(!searching)StyleStrip();
        var items=Results().ToArray();
        if(view==0)quick.FillItems(items,searching);
        else{
            busy=true;list.BeginUpdate();
            try{
                if(searching&&SameRows(items)){
                    // A narrower query can still match exactly the same rows.
                    if(list.SelectedIndex>=0)list.SelectedIndex=-1;
                    if(list.TopIndex>0)list.TopIndex=0;
                }else{
                    list.Items.Clear();list.Items.AddRange(items);
                    if(select!=null)list.SelectedIndex=Array.IndexOf(items,select);
                }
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
    void OnSplitDown(object o,MouseEventArgs e){
        if(e.Button!=MouseButtons.Left||e.Clicks>1||view!=0)return;
        quickSplit.Dragging=true;quickSplit.Capture=true;
        splitStartY=Cursor.Position.Y;splitStartTop=QuickDescTop();splitBeforeH=db.QuickH;
    }
    void OnSplitMove(object o,MouseEventArgs e){
        if(!quickSplit.Dragging)return;
        int minTop=QuickMinDescTop(),maxTop=QuickMaxDescTop();
        int nextTop=minTop>=maxTop?maxTop:Clamp(splitStartTop+(Cursor.Position.Y-splitStartY),minTop,maxTop);
        int nextH=Math.Max(68,(int)Math.Round((edit.Top-U(8)-nextTop)/ScaleFactor));
        if(db.QuickH==nextH)return;
        db.QuickH=nextH;
        LayoutQuickBody();
    }
    void EndSplitDrag(){
        if(!quickSplit.Dragging)return;
        quickSplit.Dragging=false;
        if(quickSplit.Capture)quickSplit.Capture=false;
        if(db.QuickH!=splitBeforeH)ScheduleSave();
    }
    void OnSplitUp(object o,MouseEventArgs e){if(e.Button==MouseButtons.Left)EndSplitDrag();}
    void OnSplitCaptureChanged(object o,EventArgs e){if(quickSplit.Dragging&&!quickSplit.Capture)EndSplitDrag();}
    void OnSplitDoubleClick(object o,MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        quickSplit.Dragging=false;
        if(quickSplit.Capture)quickSplit.Capture=false;
        if(db.QuickH==0)return;
        db.QuickH=0;LayoutQuickBody();ScheduleSave();
    }
    void LayoutBody(){
        bool showDesc=desc.Text.Length>0;
        desc.Visible=showDesc;
        int descTop=view==0?QuickDescTop():list.Bottom+U(4);
        if(desc.Top!=descTop){desc.Top=descTop;restore.Top=descTop;}
        int top=showDesc?desc.Bottom+U(2):descTop;
        int h=edit.Top-U(8)-top;
        if(preview.Top!=top||preview.Height!=h)preview.SetBounds(preview.Left,top,preview.Width,h);
    }
    void Tab(int i,bool refresh=true){
        view=i;strip.Visible=choose.Visible=quick.Visible=quickSplit.Visible=i==0;list.Visible=i!=0;
        if(i==0)LayoutStrip();else{quick.SetFocusIndex(-1,false);LayoutBody();}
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
        quick.SetFocusIndex(-1,false);
        if(view!=0){busy=true;try{list.ClearSelected();}finally{busy=false;}}
        SelectionChanged(true);
        if(view==0)quick.Invalidate();else list.Invalidate();
    }
    void Toggle(Entry p){
        if(p==null)return;
        bool added=!picked.Remove(p);
        if(added)picked.Add(p);
        else if(view!=0&&picked.Count==0){busy=true;try{list.ClearSelected();}finally{busy=false;}}
        SelectionChanged(true);
        if(view==0)quick.InvalidateItem(p);
        else if(added&&picked.Count>1){
            int index=list.Items.IndexOf(p);
            if(index>=0)list.Invalidate(list.GetItemRectangle(index));
        }else list.Invalidate();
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
        var oldMeta=new EntryMeta[db.Items.Count];
        for(int i=0;i<db.Items.Count;i++)oldMeta[i]=new EntryMeta(db.Items[i]);
        var oldGroups=new List<string>(db.Groups);
        var oldRecent=new List<string>(db.Recent);
        var oldPins=new List<string>(db.Pins);
        if(!mutate())return false;
        if(!Persist()){
            db.Items=oldItems;
            for(int i=0;i<oldMeta.Length;i++){oldMeta[i].Entry.Group=oldMeta[i].Group;oldMeta[i].Entry.Tags=oldMeta[i].Tags;}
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
    bool RunManageDialog(){using(var d=new GroupsDialog(db)){OpenDialog(d);return d.Changed;}}
    void Manage(){CommitManage(RunManageDialog);}
#if CHECK
    internal Action<string> TestCopyHook;
#endif
    void CopyText(Entry one=null){
        string s=one==null?preview.Text:BodyOf(one);
        if(String.IsNullOrWhiteSpace(s))return;
#if CHECK
        if(TestCopyHook!=null){TestCopyHook(s);RecordUse(one);Say("已复制");return;}
#endif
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
            case Keys.Escape:
                if((search.Focused||ActiveControl==search)&&search.TextLength>0){search.Clear();return true;}
                Collapse();return true;
            case Keys.Control|Keys.F:search.Focus();search.SelectAll();return true;
            case Keys.Control|Keys.N:Edit(null,false);return true;
            case Keys.Control|Keys.D:Favorite(StarTarget);return true;
            case Keys.F2:if(shown!=null)Edit(shown,false);return true;
            case Keys.F3:case Keys.F4:
                if(view==1&&list.Focused&&Current!=null){ShowTagPicker(list.SelectedIndex,key==Keys.F3?1:2);return true;}break;
            case Keys.Control|Keys.S:if(save.Enabled)Edit(null,true);else SaveBody();return true;
            case Keys.Control|Keys.Enter:CopyText();return true;
            case Keys.Enter:
                bool inSearch=search.Focused||ActiveControl==search;
                bool inQuick=(quick.Focused||ActiveControl==quick)&&quick.Visible;
                if(!inSearch&&!list.Focused&&!inQuick)break;
                bool query=inSearch&&search.TextLength>0;
                if(!query&&picked.Count>0)CopyText();
                else if(view==0&&quick.Count>0)CopyText(quick.FocusedEntry??quick[0]);
                else if(view!=0&&list.Items.Count>0){
                    if(Current==null)list.SelectedIndex=0;
                    CopyText(Current);
                }else if(query)Say("没有匹配项");
                return true;
            case Keys.Space:
                if(list.Focused){Toggle(Current);return true;}
                if((quick.Focused||ActiveControl==quick)&&quick.Visible&&quick.FocusedEntry!=null){Toggle(quick.FocusedEntry);return true;}
                break;
            case Keys.Delete:
                if(search.Focused||preview.Focused||groups.Focused||tags.Focused)break;
                if(picked.Count>=2){DeletePicked();return true;}
                if(list.Focused){Delete(picked.Count==1?picked[0]:Current);return true;}
                if((quick.Focused||ActiveControl==quick)&&quick.Visible){Delete(picked.Count==1?picked[0]:(quick.FocusedEntry??Current));return true;}
                break;
            case Keys.Up:case Keys.Down:
                if(search.Focused||ActiveControl==search){
                    if(list.Visible&&list.Items.Count>0){
                        list.SelectedIndex=Clamp(list.SelectedIndex+(key==Keys.Up?-1:1),0,list.Items.Count-1);return true;
                    }
                    if(quick.Visible&&quick.Count>0)return quick.StepLinear(key==Keys.Up?-1:1);
                }else if((quick.Focused||ActiveControl==quick)&&quick.Visible&&quick.Count>0)return quick.MoveFocus(key);
                break;
            case Keys.Left:case Keys.Right:
                if((quick.Focused||ActiveControl==quick)&&quick.Visible&&quick.Count>0)return quick.MoveFocus(key);
                break;
        }
        return base.ProcessCmdKey(ref m,key);
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            closing=true;
            AbortSend();
            ClearPendingClipboardRestore();
            StopTargetTracking();Watch();
            tips.Dispose();notice.Dispose();delay.Dispose();idleTrim.Dispose();fallback.Dispose();
            sendTimer.Dispose();restoreTimer.Dispose();
        }
        base.Dispose(disposing);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);ControlPaint.DrawSizeGrip(e.Graphics,Silver,Width-U(17),Height-U(17),U(14),U(14));
    }
    const int WM_ACTIVATE=0x0006,WM_NCHITTEST=0x0084,WM_INPUT=0x00FF,WM_HOTKEY=0x0312,HTCLIENT=1,HTBOTTOMRIGHT=17;
    protected override void WndProc(ref Message m){
        if(m.Msg==WM_MOUSEACTIVATE)RememberTarget(GetForegroundWindow());
        if(m.Msg==WM_ACTIVATE)OnActivation(m.WParam,m.LParam);
        if(m.Msg==WM_INPUT&&listening)ReadMouse(m.LParam);
        if(m.Msg==WM_HOTKEY){ToggleWindow();return;}
        if(m.Msg==WakeMessage&&WakeMessage!=0){OpenPanel();return;}
        base.WndProc(ref m);
        if(m.Msg==WM_NCHITTEST&&m.Result==(IntPtr)HTCLIENT){
            var pt=PointToClient(Cursor.Position);
            if(pt.X>=Width-U(19)&&pt.Y>=Height-U(19))m.Result=(IntPtr)HTBOTTOMRIGHT;
        }
    }
}
}
