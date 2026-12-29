using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;

namespace Leitschm {
public class Classic : Form {
    public static float ScaleFactor=1;
    public static int U(int v){return (int)Math.Round(v*ScaleFactor);}
    public static readonly Color Silver=Color.FromArgb(192,192,192);
    public static readonly Color Navy=Color.FromArgb(0,0,128);
    public static Icon AppIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    protected Button close,mini;
    public static Font Ui,Strong,TitleFont,CloseFont,MiniFont;
    public static void Init(){
        using(var g=Graphics.FromHwnd(IntPtr.Zero))ScaleFactor=g.DpiX/96;
        Ui=new Font("Microsoft YaHei UI",9);Strong=new Font(Ui,FontStyle.Bold);
        TitleFont=new Font("Tahoma",10,FontStyle.Bold);
        CloseFont=new Font("Arial",10,FontStyle.Bold);
        MiniFont=new Font("Arial",9,FontStyle.Bold);
    }
    public static void Frame(Graphics g,Rectangle r,bool down) {
        ControlPaint.DrawBorder3D(g,r,down?Border3DStyle.Sunken:Border3DStyle.Raised);
    }
    public Classic(string title,int width,int height,bool main=false) {
        AutoScaleMode=AutoScaleMode.None;Text=title;Font=Ui;Icon=AppIcon;
        BackColor=Silver;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        DoubleBuffered=true;ResizeRedraw=true;KeyPreview=true;
        ClientSize=new Size(U(width),U(height));StartPosition=FormStartPosition.CenterParent;
        close=Btn("×",width-25,6,19,17,delegate{Close();});close.Font=CloseFont;
        close.Anchor=AnchorStyles.Right|AnchorStyles.Top;close.TabStop=false;
        if(main){
            mini=Btn("_",width-45,6,19,17,delegate{Collapse();});
            mini.Font=MiniFont;mini.Anchor=close.Anchor;mini.TabStop=false;
        }
    }
    protected virtual void Collapse(){Close();}
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button==MouseButtons.Left&&e.Y<U(26)){
            ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);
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
    public Button Btn(string s,int x,int y,int w,int h,Action f){
        var b=Put(new Button{Text=s,BackColor=Silver,UseVisualStyleBackColor=false,FlatStyle=FlatStyle.Standard,UseMnemonic=false},x,y,w,h);
        b.Click+=(a,e)=>f();return b;
    }
    public Label Lab(string s,int x,int y,int w,int h){
        return Put(new Label{Text=s,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true},x,y,w,h);
    }
    public ComboBox Drop(int x,int y,int w,bool editable=false){
        return Put(new ComboBox{DropDownStyle=editable?ComboBoxStyle.DropDown:ComboBoxStyle.DropDownList,IntegralHeight=true,MaxDropDownItems=15},x,y,w,24);
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k){
        var cb=ActiveControl as ComboBox;
        if(cb!=null&&cb.DroppedDown&&(k==Keys.Escape||k==Keys.Enter))return base.ProcessCmdKey(ref m,k);
        if(k==Keys.Escape){Close();return true;}return base.ProcessCmdKey(ref m,k);
    }
    public static bool Confirm(IWin32Window owner,string s){
        return MessageBox.Show(owner,s,"Leitschm",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
}
public class Editor:Classic {
    public Entry Value;
    readonly TextBox title,tag,body;
    readonly ComboBox group;
    readonly ContextMenu tmenu=new ContextMenu();
    readonly Button pickTag;
    readonly bool combo;
    public Editor(Entry p,List<string> groups,IEnumerable<string> tags):base(p.Id==null?"新增提示词":"编辑提示词",398,375){
        Value=p.Clone();combo=p.Combo;
        Lab("标题",12,36,44,24);title=Put(new TextBox{Text=p.Title},59,37,326,24);
        Lab("一级标签",9,68,59,24);group=Drop(70,68,181,true);
        group.Items.AddRange(groups.ToArray());group.Text=p.Group;
        if(combo)Lab(Library.ComboTag,271,68,112,24);
        Lab("二级标签",9,100,59,24);tag=Put(new TextBox{Text=p.Tags},70,100,315,24);
        Lab("空格或逗号分隔",59,125,200,18).ForeColor=Color.FromArgb(70,70,70);
        foreach(string s in tags)tmenu.MenuItems.Add(new MenuItem(s.Replace("&","&&"),OnPickTagItem){Tag=s});
        pickTag=Btn("已有标签 ▾",285,125,100,23,ShowTagMenu);
        Lab("内容",12,133,44,22);
        body=Put(new TextBox{Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,Text=p.Body,MaxLength=1000000},12,155,373,169);
        var save=Btn("保存",207,336,85,27,Save);
        save.Image=ActionIcons.Save;save.TextImageRelation=TextImageRelation.ImageBeforeText;
        Btn("取消",300,336,85,27,Close);
        AcceptButton=save;
    }
    void ShowTagMenu(){if(tmenu.MenuItems.Count>0)tmenu.Show(pickTag,new Point(0,pickTag.Height));}
    void OnPickTagItem(object s,EventArgs e){tag.Text=String.Join(" ",Entry.Split(tag.Text+" "+(string)((MenuItem)s).Tag));}
    void Save(){
        if(title.Text.Trim()==""){title.Focus();return;}
        if(group.Text.Trim()==""){group.Focus();return;}
        if(body.Text.Trim()==""){body.Focus();return;}
        Value.Title=title.Text.Trim();Value.Group=group.Text.Trim();Value.Body=body.Text.Trim();
        Value.Tags=String.Join(" ",Entry.Split(tag.Text).Where(t=>t!=Library.ComboTag));Value.Combo=combo;Value.Mine=true;
        if(Value.Id==null)Value.Id=Guid.NewGuid().ToString("N");
        DialogResult=DialogResult.OK;
    }
    protected override void OnShown(EventArgs e){base.OnShown(e);title.Focus();}
    protected override void OnFormClosed(FormClosedEventArgs e){base.OnFormClosed(e);tmenu.Dispose();}
}
public class GroupsDialog:Classic {
    enum RemoveChoice { Cancel, TagOnly, WithItems }
    static RemoveChoice AskRemove(IWin32Window owner,string title,string text,bool allowTagOnly){
        using(var d=new Classic(title,368,168)){
            var msg=d.Lab(text,14,36,340,70);
            msg.TextAlign=ContentAlignment.TopLeft;msg.AutoEllipsis=false;
            RemoveChoice choice=RemoveChoice.Cancel;
            var keep=d.Btn("只删标签",14,122,96,28,()=>{choice=RemoveChoice.TagOnly;d.Close();});
            keep.Enabled=allowTagOnly;
            var all=d.Btn("连同内容删除",118,122,132,28,()=>{choice=RemoveChoice.WithItems;d.Close();});
            all.ForeColor=Color.Maroon;
            var cancel=d.Btn("取消",258,122,96,28,d.Close);
            d.CancelButton=cancel;
            d.Shown+=(s,e)=>cancel.Focus();
            d.ShowDialog(owner);
            return choice;
        }
    }
    public bool Changed;
    readonly Library db;
    readonly ComboBox level;
    readonly ListBox ls;
    readonly TextBox box;
    readonly Button add,renameButton;
    public GroupsDialog(Library db):base("标签管理",322,338) {
        this.db=db;
        level=Drop(12,36,298);
        level.Items.AddRange(new[]{"一级标签","二级标签"});level.SelectedIndex=0;
        ls=Put(new ListBox{IntegralHeight=false},12,67,298,142);
        box=Put(new TextBox(),12,219,298,25);
        Reset();Changed=false;
        ls.SelectedIndexChanged+=OnSelect;
        add=Btn("新建",12,250,94,26,AddGroup);
        renameButton=Btn("重命名",114,250,94,26,RenameItem);
        level.SelectedIndexChanged+=OnLevelChanged;
        Btn("移除",216,250,94,26,RemoveItem);
        Btn("完成",216,299,94,27,Close);
    }
    void Reset(){
        ls.Items.Clear();
        ls.Items.AddRange(level.SelectedIndex==0?db.Groups.ToArray():db.AllTags());
        box.Clear();Changed=true;
    }
    void OnSelect(object s,EventArgs e){if(ls.SelectedIndex>=0)box.Text=(string)ls.SelectedItem;}
    void AddGroup(){Apply(false);}
    void RenameItem(){Apply(true);}
    void Apply(bool rename){
        string value=box.Text.Trim(),old=(string)ls.SelectedItem;
        if(level.SelectedIndex==1){
            var parts=Entry.Split(value);
            if(old==null||value==old||value==Library.ComboTag||parts.Length!=1||parts[0]!=value){box.SelectAll();box.Focus();return;}
            bool sameCaseDiff=String.Equals(old,value,StringComparison.OrdinalIgnoreCase);
            string existing=null;
            foreach(string x in ls.Items)if(String.Equals(x,value,StringComparison.OrdinalIgnoreCase)){existing=x;break;}
            if(!sameCaseDiff&&existing!=null&&!Confirm(this,"将「"+old+"」合并到「"+existing+"」？"))return;
            db.ReplaceTag(old,value);Reset();ls.SelectedItem=value;return;
        }
        if(value==""||db.Groups.Contains(value)||rename&&old==null){box.Focus();box.SelectAll();return;}
        if(rename){
            foreach(var p in db.Items)if(p.Group==old)p.Group=value;
            int idx=db.Groups.IndexOf(old);if(idx>=0)db.Groups[idx]=value;
            for(int i=0;i<db.Pins.Count;i++)if(db.Pins[i]=="1"+old)db.Pins[i]="1"+value;
        }else db.Groups.Add(value);
        Reset();ls.SelectedItem=value;
    }
    void OnLevelChanged(object s,EventArgs e){
        bool was=Changed;Reset();Changed=was;add.Visible=level.SelectedIndex==0;
        renameButton.SetBounds(Classic.U(add.Visible?114:12),add.Top,Classic.U(add.Visible?94:196),add.Height);
        renameButton.Text=add.Visible?"重命名":"重命名 / 合并";
    }
    void RemoveItem(){
        string g=(string)ls.SelectedItem;if(g==null)return;
        if(level.SelectedIndex==1){
            int count=0;
            foreach(var x in db.Items)if(x.Labels.Contains(g,StringComparer.OrdinalIgnoreCase))count++;
            RemoveChoice choice=count==0?RemoveChoice.TagOnly:AskRemove(this,"移除二级标签",
                "有 "+count+" 条提示词带有二级标签「"+g+"」。\r\n可只移除该标签并保留内容，或连同这 "+count+" 条内容一起删除。",true);
            if(choice==RemoveChoice.Cancel)return;
            db.RemoveTag(g,choice==RemoveChoice.WithItems);Reset();
            return;
        }
        int n=0;
        foreach(var x in db.Items)if(x.Group==g)n++;
        RemoveChoice pick=n==0?RemoveChoice.TagOnly:AskRemove(this,"移除一级标签",
            g=="未分类"
                ?"「未分类」下有 "+n+" 条提示词，无法只删标签。\r\n如需移除，可连同这 "+n+" 条内容一起删除。"
                :"一级标签「"+g+"」下有 "+n+" 条提示词。\r\n只删标签会把内容移到「未分类」，也可连同内容一起删除。",
            g!="未分类");
        if(pick==RemoveChoice.Cancel)return;
        db.RemoveGroup(g,pick==RemoveChoice.WithItems);Reset();
    }
}
public class Rail:Form {
    internal static Size ButtonSize {get{return new Size(2*Classic.U(19),2*Classic.U(17));}}
    public event Action Wake,Placed;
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
        if(m.Msg==0x21&&BeforeActivate!=null){
            BeforeActivate();
            if(((m.LParam.ToInt64()>>16)&0xffff)==0x201){m.Result=(IntPtr)3;return;}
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
