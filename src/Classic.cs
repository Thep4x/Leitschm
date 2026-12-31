using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;

namespace Leitschm {
public class Classic : Form {
    public static float ScaleFactor=1;
    public static int U(int v){return (int)Math.Round(v*ScaleFactor);}
    public static readonly Color Silver=Color.FromArgb(192,192,192);
    public static readonly Color Navy=Color.FromArgb(0,0,128);
    public static Icon AppIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    protected Button close,mini;
    internal static Font UiZh,StrongZh,UiEn,StrongEn;
    public static Font Ui,Strong,TitleFont,CloseFont,MiniFont;
    public static void Init(){
        using(var g=Graphics.FromHwnd(IntPtr.Zero))ScaleFactor=g.DpiX/96;
        UiZh=new Font("Microsoft YaHei UI",9);StrongZh=new Font(UiZh,FontStyle.Bold);
        UiEn=new Font("Segoe UI",9);StrongEn=new Font(UiEn,FontStyle.Bold);
        SyncFont();
        TitleFont=new Font("Tahoma",10,FontStyle.Bold);
        CloseFont=new Font("Arial",10,FontStyle.Bold);
        MiniFont=new Font("Arial",9,FontStyle.Bold);
    }
    public static void SyncFont(){Ui=T.En?UiEn:UiZh;Strong=T.En?StrongEn:StrongZh;}
    public static void Frame(Graphics g,Rectangle r,bool down) {
        ControlPaint.DrawBorder3D(g,r,down?Border3DStyle.Sunken:Border3DStyle.Raised);
    }
    public Classic(string title,int width,int height,bool main=false) {
        AutoScaleMode=AutoScaleMode.None;Text=title;Font=Ui;Icon=AppIcon;
        BackColor=Silver;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        DoubleBuffered=true;ResizeRedraw=true;KeyPreview=true;
        ClientSize=new Size(U(width),U(height));StartPosition=FormStartPosition.CenterParent;
        close=Btn("×",width-25,6,19,17,OnCloseClick);close.Font=CloseFont;
        close.Anchor=AnchorStyles.Right|AnchorStyles.Top;close.TabStop=false;
        if(main){
            mini=Btn("_",width-45,6,19,17,OnMiniClick);
            mini.Font=MiniFont;mini.Anchor=close.Anchor;mini.TabStop=false;
        }
    }
    protected void OnCloseClick(object s,EventArgs e){Close();}
    void OnMiniClick(object s,EventArgs e){Collapse();}
    protected virtual void Collapse(){Close();}
    internal const int WM_CANCELMODE=0x001F,WM_MOUSEACTIVATE=0x0021,WM_NCLBUTTONDOWN=0x00A1,WM_LBUTTONDOWN=0x0201,WM_LBUTTONDBLCLK=0x0203,HTCAPTION=2,MA_NOACTIVATE=3;
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
    [StructLayout(LayoutKind.Sequential)]
    struct NativeMsg { public IntPtr hwnd; public uint msg; public IntPtr w,l; public uint time; public Point pt; }
    [DllImport("user32.dll")]static extern bool PeekMessage(out NativeMsg m,IntPtr h,uint min,uint max,uint remove);
    [DllImport("user32.dll")]internal static extern short GetAsyncKeyState(int key);
    Control suppressedToggle;
    int suppressedToggleTick;
    protected bool ConsumeToggleReopen(Control trigger){
        if(suppressedToggle!=trigger)return false;
        suppressedToggle=null;
        return (uint)(Environment.TickCount-suppressedToggleTick)<500;
    }
    protected void SuppressToggleReopen(Control trigger){
        if(!(trigger is Button)||!trigger.IsHandleCreated)return;
        NativeMsg msg;
        bool drained=false;
        while(PeekMessage(out msg,trigger.Handle,WM_LBUTTONDOWN,WM_LBUTTONDBLCLK,1))drained=true;
        if(trigger.Capture)SendMessage(trigger.Handle,WM_CANCELMODE,IntPtr.Zero,IntPtr.Zero);
        if(!drained&&GetAsyncKeyState(1)<0&&trigger.ClientRectangle.Contains(trigger.PointToClient(Cursor.Position))){
            suppressedToggle=trigger;suppressedToggleTick=Environment.TickCount;
        }
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button==MouseButtons.Left&&e.Y<U(26)){
            ReleaseCapture();SendMessage(Handle,WM_NCLBUTTONDOWN,(IntPtr)HTCAPTION,IntPtr.Zero);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;Frame(g,ClientRectangle,false);
        Rectangle bar=new Rectangle(U(3),U(3),Width-2*U(3),U(23));
        if(bar.Width>0&&bar.Height>0)using(var fill=new LinearGradientBrush(bar,Navy,Color.FromArgb(16,132,208),0f))g.FillRectangle(fill,bar);
        g.DrawIcon(Icon,new Rectangle(U(7),U(6),U(16),U(16)));
        TextRenderer.DrawText(g,Text,Text=="Leitschm"?TitleFont:Strong,new Rectangle(U(28),U(3),Width-U(80),U(22)),Color.White,
            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
    }
    public T Put<T>(T c,int x,int y,int w,int h) where T:Control {
        c.SetBounds(U(x),U(y),U(w),U(h));Controls.Add(c);return c;
    }
    public Button Btn(string s,int x,int y,int w,int h,EventHandler f){
        var b=Put(new Button{Text=s,BackColor=Silver,UseVisualStyleBackColor=false,FlatStyle=FlatStyle.Standard,UseMnemonic=false},x,y,w,h);
        if(f!=null)b.Click+=f;return b;
    }
    public Label Lab(string s,int x,int y,int w,int h){
        return Put(new Label{Text=s,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true},x,y,w,h);
    }
    public ComboBox Drop(int x,int y,int w,bool editable=false){
        return Put(new ComboBox{DropDownStyle=editable?ComboBoxStyle.DropDown:ComboBoxStyle.DropDownList,IntegralHeight=true,MaxDropDownItems=15},x,y,w,24);
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k){
        if(k==(Keys.Control|Keys.A)){
            var tb=ActiveControl as TextBoxBase;
            if(tb!=null){tb.SelectAll();return true;}
        }
        var cb=ActiveControl as ComboBox;
        if(cb!=null&&cb.DroppedDown&&(k==Keys.Escape||k==Keys.Enter))return base.ProcessCmdKey(ref m,k);
        if(k==Keys.Escape){Close();return true;}return base.ProcessCmdKey(ref m,k);
    }
    public static bool Confirm(IWin32Window owner,string s){
        return MessageBox.Show(owner,s,"Leitschm",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
#if CHECK
    internal bool TestCmdKey(Keys k){Message m=new Message();return ProcessCmdKey(ref m,k);}
#endif
}
public class Editor:Classic {
    public Entry Value;
    readonly TextBox title,tag,body;
    readonly ComboBox group;
    readonly ContextMenu tmenu=new ContextMenu();
    readonly Button pickTag;
    readonly bool combo;
    public Editor(Entry p,List<string> groups,string[] tags):base(p.Id==null?T.S("新增提示词"):T.S("编辑提示词"),398,375){
        Value=p.Clone();combo=p.Combo;
        Lab(T.S("标题"),12,36,44,24);title=Put(new TextBox{Text=p.Title},59,37,326,24);
        Lab(T.S("一级标签"),9,68,59,24);group=Drop(70,68,181,true);
        group.Items.AddRange(groups.ToArray());group.Text=p.Group;
        if(combo)Lab(T.S(Library.ComboTag),271,68,112,24);
        Lab(T.S("二级标签"),9,100,59,24);tag=Put(new TextBox{Text=p.Tags},70,100,315,24);
        Lab(T.S("空格或逗号分隔"),59,125,200,18).ForeColor=Color.FromArgb(70,70,70);
        for(int i=0;i<tags.Length;i++)tmenu.MenuItems.Add(new MenuItem(tags[i].Replace("&","&&"),OnPickTagItem){Tag=tags[i]});
        pickTag=Btn(T.S("已有标签 ▾"),285,125,100,23,ShowTagMenu);
        Lab(T.S("内容"),12,133,44,22);
        body=Put(new TextBox{Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,Text=p.Body,MaxLength=1000000},12,155,373,169);
        var save=Btn(T.S("保存"),207,336,85,27,Save);
        Btn(T.S("取消"),300,336,85,27,OnCloseClick);
        AcceptButton=save;
    }
    void ShowTagMenu(object s,EventArgs e){
        if(ConsumeToggleReopen(pickTag)||tmenu.MenuItems.Count==0)return;
        tmenu.Show(pickTag,new Point(0,pickTag.Height));
        SuppressToggleReopen(pickTag);
    }
    void OnPickTagItem(object s,EventArgs e){tag.Text=String.Join(" ",Entry.Split(tag.Text+" "+(string)((MenuItem)s).Tag));}
    void Save(object s,EventArgs e){
        string name=title.Text.Trim(),category=group.Text.Trim(),text=body.Text;
        if(name==""){title.Focus();return;}
        if(category==""){group.Focus();return;}
        if(String.IsNullOrWhiteSpace(text)){body.Focus();return;}
        Value.Title=name;Value.Group=category;Value.Body=text;
        Value.Tags=Entry.JoinTags(Entry.Split(tag.Text));Value.Combo=combo;Value.Mine=true;
        if(Value.Id==null)Value.Id=Guid.NewGuid().ToString("N");
        DialogResult=DialogResult.OK;
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k){
        if(k==(Keys.Control|Keys.S)||k==(Keys.Control|Keys.Enter)){Save(this,EventArgs.Empty);return true;}
        return base.ProcessCmdKey(ref m,k);
    }
    protected override void OnShown(EventArgs e){base.OnShown(e);title.Focus();}
    protected override void OnFormClosed(FormClosedEventArgs e){base.OnFormClosed(e);tmenu.Dispose();}
}
public class GroupsDialog:Classic {
    enum RemoveChoice { Cancel, TagOnly, WithItems }
    static void FocusCancel(object s,EventArgs e){var b=((Form)s).CancelButton as Control;if(b!=null)b.Focus();}
    static RemoveChoice AskRemove(IWin32Window owner,string title,string text,bool allowTagOnly){
        using(var d=new Classic(title,368,168)){
            var msg=d.Lab(text,14,36,340,70);
            msg.TextAlign=ContentAlignment.TopLeft;msg.AutoEllipsis=false;
            var keep=d.Btn(T.S("只删标签"),14,122,96,28,null);
            keep.DialogResult=DialogResult.Yes;keep.Enabled=allowTagOnly;
            var all=d.Btn(T.S("连同内容删除"),118,122,132,28,null);
            all.DialogResult=DialogResult.No;all.ForeColor=Color.Maroon;
            var cancel=d.Btn(T.S("取消"),258,122,96,28,null);
            cancel.DialogResult=DialogResult.Cancel;
            d.CancelButton=cancel;
            d.Shown+=FocusCancel;
            var res=d.ShowDialog(owner);
            return res==DialogResult.Yes?RemoveChoice.TagOnly:res==DialogResult.No?RemoveChoice.WithItems:RemoveChoice.Cancel;
        }
    }
    public bool Changed;
    readonly Library db;
    readonly ComboBox level;
    readonly ListBox ls;
    readonly TextBox box;
    readonly Button add,renameButton;
    public GroupsDialog(Library db):base(T.S("标签管理"),322,338) {
        this.db=db;
        level=Drop(12,36,298);
        level.Items.AddRange(new[]{T.S("一级标签"),T.S("二级标签")});level.SelectedIndex=0;
        ls=Put(new ListBox{IntegralHeight=false},12,67,298,142);
        box=Put(new TextBox(),12,219,298,25);
        Reset();Changed=false;
        ls.SelectedIndexChanged+=OnSelect;
        add=Btn(T.S("新建"),12,250,94,26,OnApplyClick);
        renameButton=Btn(T.S("重命名"),114,250,94,26,OnApplyClick);
        level.SelectedIndexChanged+=OnLevelChanged;
        Btn(T.S("移除"),216,250,94,26,RemoveItem);
        Btn(T.S("完成"),216,299,94,27,OnCloseClick);
    }
    void Reset(){
        ls.Items.Clear();
        ls.Items.AddRange(level.SelectedIndex==0?db.Groups.ToArray():db.AllTags());
        box.Clear();Changed=true;
    }
    void OnSelect(object s,EventArgs e){if(ls.SelectedIndex>=0)box.Text=(string)ls.SelectedItem;}
    void OnApplyClick(object s,EventArgs e){Apply(s==renameButton);}
    void Apply(bool rename){
        string value=box.Text.Trim(),old=(string)ls.SelectedItem;
        if(level.SelectedIndex==1){
            var parts=Entry.Split(value);
            if(old==null||value==old||Library.IsReservedTag(value)||parts.Length!=1||parts[0]!=value){box.SelectAll();box.Focus();return;}
            bool sameCaseDiff=String.Equals(old,value,StringComparison.OrdinalIgnoreCase);
            string existing=null;
            for(int i=0;i<ls.Items.Count;i++){string x=(string)ls.Items[i];if(String.Equals(x,value,StringComparison.OrdinalIgnoreCase)){existing=x;break;}}
            if(!sameCaseDiff&&existing!=null&&!Confirm(this,T.F("将「{0}」合并到「{1}」？",old,existing)))return;
            db.ReplaceTag(old,value);Reset();ls.SelectedItem=value;return;
        }
        if(value==""||db.Groups.Contains(value)||rename&&old==null){box.Focus();box.SelectAll();return;}
        if(rename){
            for(int i=0;i<db.Items.Count;i++)if(db.Items[i].Group==old)db.Items[i].Group=value;
            int idx=db.Groups.IndexOf(old);if(idx>=0)db.Groups[idx]=value;
            for(int i=0;i<db.Pins.Count;i++)if(db.Pins[i]=="1"+old)db.Pins[i]="1"+value;
        }else db.Groups.Add(value);
        Reset();ls.SelectedItem=value;
    }
    void OnLevelChanged(object s,EventArgs e){
        bool was=Changed;Reset();Changed=was;add.Visible=level.SelectedIndex==0;
        renameButton.SetBounds(Classic.U(add.Visible?114:12),add.Top,Classic.U(add.Visible?94:196),add.Height);
        renameButton.Text=add.Visible?T.S("重命名"):T.S("重命名 / 合并");
    }
    void RemoveItem(object s,EventArgs e){
        string g=(string)ls.SelectedItem;if(g==null)return;
        if(level.SelectedIndex==1){
            int count=0;
            for(int i=0;i<db.Items.Count;i++)if(Entry.HasLabel(db.Items[i].Labels,g))count++;
            RemoveChoice choice=count==0?RemoveChoice.TagOnly:AskRemove(this,T.S("移除二级标签"),
                T.N(count,"有 {0} 条提示词带有二级标签「{1}」。\r\n可只移除该标签并保留内容，或连同这 {0} 条内容一起删除。",g),true);
            if(choice==RemoveChoice.Cancel)return;
            db.RemoveTag(g,choice==RemoveChoice.WithItems);Reset();
            return;
        }
        int n=0;
        for(int i=0;i<db.Items.Count;i++)if(db.Items[i].Group==g)n++;
        bool isUncat=g==T.S("未分类");
        RemoveChoice pick=n==0?RemoveChoice.TagOnly:AskRemove(this,T.S("移除一级标签"),
            isUncat?T.N(n,"「未分类」下有 {0} 条提示词，无法只删标签。\r\n如需移除，可连同这 {0} 条内容一起删除。")
                   :T.N(n,"一级标签「{1}」下有 {0} 条提示词。\r\n只删标签会把内容移到「未分类」，也可连同内容一起删除。",g),
            !isUncat);
        if(pick==RemoveChoice.Cancel)return;
        db.RemoveGroup(g,pick==RemoveChoice.WithItems);Reset();
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k){
        if(k==Keys.Enter&&box.Focused&&level.SelectedIndex==1){Apply(true);return true;}
        if(k==Keys.Delete&&ls.Focused&&ls.SelectedIndex>=0){RemoveItem(ls,EventArgs.Empty);return true;}
        return base.ProcessCmdKey(ref m,k);
    }
}
public class Rail:Form {
    internal static Size ButtonSize {get{return new Size(2*Classic.U(19),2*Classic.U(17));}}
    public Action Wake,Placed;
    internal Action BeforeActivate;
    public bool ByHover,BlockHover;
    Point offset,start;
    bool dragging;
    Timer wait=new Timer{Interval=300};
    public Rail(){
        BackColor=Classic.Silver;DoubleBuffered=true;
        ShowInTaskbar=false;TopMost=true;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;MaximumSize=Size=ButtonSize;
        wait.Tick+=OnWaitTick;
    }
    void OnWaitTick(object o,EventArgs e){wait.Stop();if(Visible&&Bounds.Contains(Cursor.Position)&&!dragging&&ByHover&&!BlockHover)Wake();}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);if(ByHover&&!BlockHover)wait.Start();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);BlockHover=false;wait.Stop();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;wait.Stop();offset=e.Location;start=Location;dragging=true;Capture=true;Invalidate();}
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(dragging)Location=new Point(Cursor.Position.X-offset.X,Cursor.Position.Y-offset.Y);}
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);if(!dragging)return;dragging=false;Capture=false;Invalidate();
        if(Math.Abs(start.X-Left)+Math.Abs(start.Y-Top)<Classic.U(4))Wake();else Placed();
    }
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(dragging&&!Capture){dragging=false;Invalidate();}}
    protected override void WndProc(ref Message m){
        if(m.Msg==Classic.WM_MOUSEACTIVATE&&BeforeActivate!=null){
            BeforeActivate();
            if(((m.LParam.ToInt64()>>16)&0xffff)==Classic.WM_LBUTTONDOWN){m.Result=(IntPtr)Classic.MA_NOACTIVATE;return;}
        }
        base.WndProc(ref m);
    }
    protected override CreateParams CreateParams{
        get{var cp=base.CreateParams;cp.Style|=unchecked((int)0x80000000);cp.Width=ButtonSize.Width;cp.Height=ButtonSize.Height;return cp;}
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;ControlPaint.DrawButton(g,ClientRectangle,dragging?ButtonState.Pushed:ButtonState.Normal);
        int size=2*Classic.U(13);
        g.DrawIcon(Classic.AppIcon,new Rectangle((Width-size)/2,(Height-size)/2,size,size));
    }
    protected override void Dispose(bool disposing){if(disposing)wait.Dispose();base.Dispose(disposing);}
}
}
