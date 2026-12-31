using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Timer=System.Windows.Forms.Timer;

// Enable WinForms UTF-8 CF_HTML handling even when built directly with csc.exe.
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace Leitschm {
public partial class Window {
    [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll",SetLastError=true)]static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint RegisterWindowMessage(string id);
    [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,uint id,IntPtr w,IntPtr l);
    [DllImport("kernel32.dll")]static extern bool SetProcessWorkingSetSize(IntPtr process,IntPtr min,IntPtr max);
    public static readonly string DataFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Leitschm.json");
    static string InstanceName(){
        uint n=2166136261;foreach(var c in DataFile.ToUpperInvariant()){n=unchecked((n^c)*16777619);}
        return "Leitschm_8DC1DF_"+n;
    }
    const uint MOD_NOREPEAT_CTRL_ALT=0x4003;
    const uint SWP_NOACTIVATE_KEEP=0x0013; // SWP_NOSIZE|SWP_NOMOVE|SWP_NOACTIVATE
    static readonly uint WakeMessage=RegisterWindowMessage(InstanceName());
    static readonly uint[] HotKeys={(uint)Keys.Q,(uint)Keys.P,(uint)Keys.Space};
    static readonly string[] HotKeyNames={"Ctrl+Alt+Q","Ctrl+Alt+P","Ctrl+Alt+Space"};
    static string HotLabel(int i){return i>=0&&i<HotKeyNames.Length?HotKeyNames[i]:T.S("关闭");}
    static readonly string[] Joiners={"\r\n","\r\n\r\n"," ",""};
    static readonly string[] JoinZh={"换行","空一行","空格","连续"};
    Timer delay=new Timer{Interval=550};
    Timer idleTrim=new Timer{Interval=12000};
    Rail rail;
    NotifyIcon tray;
    bool closing,registered,dirty,suspended;
    string HotName(){return HotLabel(db.Hot);}
    void SetHot(){
        if(registered)UnregisterHotKey(Handle,29);
        registered=db.Hot!=3&&RegisterHotKey(Handle,29,MOD_NOREPEAT_CTRL_ALT,HotKeys[db.Hot]);
        NormalStatus();
        if(tray!=null)tray.Text="Leitschm"+(registered?"  "+HotName():"");
    }
    static int Clamp(int v,int min,int max){return Math.Max(min,Math.Min(v,max));}
    void Fit(){
        Rectangle a=Screen.FromRectangle(Bounds).WorkingArea;
        if(Width>a.Width||Height>a.Height)Size=new Size(Math.Min(Width,a.Width),Math.Min(Height,a.Height));
        int x=Clamp(Left,a.Left,a.Right-Width),y=Clamp(Top,a.Top,a.Bottom-Height);
        if(x!=Left||y!=Top)Location=new Point(x,y);
    }
    void RememberCurrentForeground(){RememberTarget(GetForegroundWindow());}
    void OnRailClosing(object s,FormClosingEventArgs e){if(!closing&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;rail.Hide();}}
    internal Rail EnsureRail(){
        if(rail!=null||closing)return rail;
        rail=new Rail{ByHover=db.Hover};
        rail.BeforeActivate=RememberCurrentForeground;
        rail.Wake=HoverPanel;
        rail.Placed=PlaceFromButton;
        rail.ContextMenu=TrayMenu(false);
        rail.FormClosing+=OnRailClosing;
        return rail;
    }
    internal void TrimMemory(){
        idleTrim.Stop();
        if(Visible||closing||IsDisposed)return;
        if(sending||pendingRestore!=null){idleTrim.Start();return;}
        menuEntry=null;
        if(rowPicker==null)rowPickerEntry=null;
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode=System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        SetProcessWorkingSetSize(GetCurrentProcess(),(IntPtr)(-1),(IntPtr)(-1));
    }
    void OnTrayClick(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left)OpenPanel();}
    void OnWindowResizeEnd(object s,EventArgs e){
        var area=Screen.FromRectangle(Bounds).WorkingArea;int y=Top;
        draggedPosition=null;
        if(Math.Abs(y-area.Top)<U(16))y=area.Top;
        if(Math.Abs(y+Height-area.Bottom)<U(16))y=area.Bottom-Height;
        if(y!=Top)Top=y;
        Fit();Remember();
    }
    void OnIdleTrimTick(object s,EventArgs e){TrimMemory();}
    void OnWindowVisibleChanged(object s,EventArgs e){
        if(closing)return;
        Watch();
        idleTrim.Stop();
        if(!Visible)idleTrim.Start();
    }
    void OnDelayTick(object s,EventArgs e){
        // Modal dialogs run their own message loop. Never save an in-progress tag edit.
        if(suspended)return;
        delay.Stop();if(dirty)Persist(false,false);
    }
    void OnShellShown(object s,EventArgs e){SetHot();StartTargetTracking();}
    void OnWindowClosing(object s,FormClosingEventArgs e){
        bool userClose=e.CloseReason==CloseReason.UserClosing;
        if(!closing&&userClose){e.Cancel=true;Hide();return;}
        closing=true;
        idleTrim.Stop();
        AbortSend();
        FlushPendingClipboardRestore();
        if(dirty&&!Persist(!userClose,false)&&userClose){closing=false;e.Cancel=true;OpenPanel();return;}
        StopTargetTracking();Watch();if(registered)UnregisterHotKey(Handle,29);
        if(tray!=null){tray.Visible=false;if(tray.ContextMenu!=null)tray.ContextMenu.Dispose();tray.Dispose();tray=null;}
        if(rail!=null){if(rail.ContextMenu!=null)rail.ContextMenu.Dispose();rail.Dispose();rail=null;}
    }
    void StartShell(){
        var a=Screen.FromPoint(Cursor.Position).WorkingArea;
        Size=new Size(U(Clamp(db.W,370,3000)),U(Clamp(db.H,410,3000)));
        Location=db.X==-100000?new Point(a.Right-Width-U(18),a.Bottom-Height-U(18)):new Point(db.X,db.Y);
        Fit();
        tray=new NotifyIcon{Icon=Icon,Text="Leitschm",Visible=true};
        tray.ContextMenu=TrayMenu(true);
        tray.MouseClick+=OnTrayClick;
        ResizeEnd+=OnWindowResizeEnd;
        fallback.Tick+=Poll;
        idleTrim.Tick+=OnIdleTrimTick;
        VisibleChanged+=OnWindowVisibleChanged;
        delay.Tick+=OnDelayTick;
        Shown+=OnShellShown;
        FormClosing+=OnWindowClosing;
    }
    void Remember(){
        int x=Left,y=Top,w=(int)Math.Round(Width/ScaleFactor),h=(int)Math.Round(Height/ScaleFactor);
        if(db.X==x&&db.Y==y&&db.W==w&&db.H==h)return;
        db.X=x;db.Y=y;db.W=w;db.H=h;
        ScheduleSave();
    }
    void ScheduleSave(){dirty=true;delay.Stop();delay.Start();}
#if CHECK
    internal Func<bool> TestPersistHook;
#endif
    bool Persist(bool quiet=false,bool backup=true){
        delay.Stop();dirty=true;
#if CHECK
        if(TestPersistHook!=null){
            if(TestPersistHook()){dirty=false;return true;}
            return false;
        }
#endif
        try{db.Save(DataFile,backup);dirty=false;return true;}
        catch(Exception ex){if(!quiet)Warn(T.S("词库未保存，请检查程序目录的写入权限。\r\n")+ex.Message);return false;}
    }
    void HoverPanel(){
        if(closing||suspended)return;
        RememberTarget(GetForegroundWindow());
        if(rail!=null)rail.Hide();Fit();hovering=true;
        try{Show();SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,SWP_NOACTIVATE_KEEP);}finally{hovering=false;}
        passiveOpen=true;
    }
    bool hovering;
    protected override bool ShowWithoutActivation{get{return hovering;}}
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
    void OpenPanel(){
        if(suspended||closing)return;
        RememberTarget(GetForegroundWindow());
        if(rail!=null)rail.Hide();Fit();Show();Activate();SetForegroundWindow(Handle);search.Focus();search.SelectAll();
    }
    void ToggleWindow(){
        if(suspended)return;
        if(Visible&&(ContainsFocus||passiveOpen&&target.HasValue&&target.Value.IsForeground())){Collapse();return;}
        HoverPanel();
    }
    bool passiveOpen;
    protected override void Collapse(){
        if(suspended||closing||tray==null)return;
        var r=EnsureRail();if(r==null)return;
        passiveOpen=false;
        r.Location=ButtonPosition(Screen.FromRectangle(Bounds).WorkingArea);
        r.BlockHover=r.Bounds.Contains(Cursor.Position);
        suspended=true;Hide();r.Show();suspended=false;
    }
    Point? draggedPosition;
    Point RailOffset {get{var sz=Rail.ButtonSize;return new Point(mini.Left-(sz.Width-mini.Width)/2,mini.Top-(sz.Height-mini.Height)/2);}}
    Point ButtonPosition(Rectangle a){
        var sz=Rail.ButtonSize;
        int x=Left<=a.Left?a.Left:Right>=a.Right?a.Right-sz.Width:Left+RailOffset.X;
        var p=draggedPosition??new Point(x,Top+RailOffset.Y);
        return new Point(Clamp(p.X,a.Left,a.Right-sz.Width),Clamp(p.Y,a.Top,a.Bottom-sz.Height));
    }
    void PlaceFromButton(){
        var a=Screen.FromRectangle(rail.Bounds).WorkingArea;
        int x=Clamp(rail.Left,a.Left,a.Right-rail.Width),y=Clamp(rail.Top,a.Top,a.Bottom-rail.Height);
        rail.Location=new Point(x,y);
        draggedPosition=rail.Location;
        Location=new Point(Clamp(x-RailOffset.X,a.Left,a.Right-Width),Clamp(y-RailOffset.Y,a.Top,a.Bottom-Height));
        Remember();
    }
    void ResumeDraftEdit(){OpenPanel();ReviewDraft();}
    int PendingEdits {get{return drafts.Count+(changed?1:0);}}
    void Quit(){
        int pending=PendingEdits;
        if(pending>0&&!Ask(T.N(pending,"还有 {0} 条正文未保存，放弃改动并退出吗？"))){
            BeginInvoke((Action)ResumeDraftEdit);return;
        }
        closing=true;Close();
    }
    void DeferDispose(IDisposable d){
        if(!IsDisposed&&IsHandleCreated)BeginInvoke((Action)d.Dispose);
        else d.Dispose();
    }
    DialogResult OpenDialog(Form d){
        bool before=suspended;suspended=true;
        try{return d.ShowDialog(this);}finally{suspended=before;}
    }
    bool Ask(string msg){
        bool before=suspended;suspended=true;
        try{return Confirm(this,msg);}finally{suspended=before;}
    }
    void Warn(string msg){
        bool before=suspended;suspended=true;
        try{MessageBox.Show(this,msg,"Leitschm",MessageBoxButtons.OK,MessageBoxIcon.Exclamation);}finally{suspended=before;}
    }
    void Popup(ContextMenu m,Control c,Point p){
        bool before=suspended;suspended=true;
        try{m.Show(c,p);}finally{SuppressToggleReopen(c);DeferDispose(m);suspended=before;}
    }
    ContextMenu TrayMenu(bool canCollapse){
        var m=new ContextMenu();m.MenuItems.Add(CmdMenu(T.S("打开 Leitschm"),Cmd.Open));
        if(canCollapse)m.MenuItems.Add(CmdMenu(T.S("收起"),Cmd.Collapse));
        m.MenuItems.Add("-");
        m.MenuItems.Add(CmdMenu(T.S("退出"),Cmd.Quit));
        return m;
    }
    void OnToggleAfterCopy(object s,EventArgs e){db.AfterCopy=!db.AfterCopy;ScheduleSave();}
    void OnToggleAutoEnter(object s,EventArgs e){db.AutoEnter=!db.AutoEnter;UpdateSendTip();ScheduleSave();}
    void OnToggleLang(object s,EventArgs e){ApplyLanguage(!T.En,true);ScheduleSave();}
    void OnPickHotKey(object s,EventArgs e){
        int i=(int)((MenuItem)s).Tag,old=db.Hot;
        db.Hot=i;SetHot();
        if(i!=3&&!registered){db.Hot=old;SetHot();Say(T.S("快捷键不可用"));}
        else ScheduleSave();
    }
    void OnPickJoiner(object s,EventArgs e){
        string v=(string)((MenuItem)s).Tag;
        if(db.Joiner==v)return;
        db.Joiner=v;if(picked.Count>1)RefreshBody();ScheduleSave();
    }
    ContextMenu BuildOptionsMenu(){
        var m=new ContextMenu();
        m.MenuItems.Add(T.S("复制后收起"),OnToggleAfterCopy).Checked=db.AfterCopy;
        m.MenuItems.Add(T.S("写入后自动按回车"),OnToggleAutoEnter).Checked=db.AutoEnter;
        var hk=m.MenuItems.Add(T.S("唤出快捷键"));
        for(int j=0;j<4;j++){
            var item=new MenuItem(HotLabel(j),OnPickHotKey){Tag=j,Checked=db.Hot==j};
            hk.MenuItems.Add(item);
        }
        var join=m.MenuItems.Add(T.S("组合分隔"));
        for(int j=0;j<Joiners.Length;j++){
            var item=new MenuItem(T.S(JoinZh[j]),OnPickJoiner){Tag=Joiners[j],Checked=db.Joiner==Joiners[j]};
            join.MenuItems.Add(item);
        }
        m.MenuItems.Add(T.S("切换为 English"),OnToggleLang);
        m.MenuItems.Add("-");
        m.MenuItems.Add(CmdMenu(T.S("导入合并…"),Cmd.Import));
        m.MenuItems.Add(CmdMenu(T.S("仅导出提示词…"),Cmd.ExportPrompts));
        m.MenuItems.Add(CmdMenu(T.S("导出完整备份…"),Cmd.Export));
        m.MenuItems.Add("-");m.MenuItems.Add(CmdMenu(T.S("退出"),Cmd.Quit));
        return m;
    }
    void ShowOptions(){
        if(ConsumeToggleReopen(optionsButton))return;
        Popup(BuildOptionsMenu(),optionsButton,new Point(0,optionsButton.Height));
    }
    void Transfer(bool export,bool promptsOnly=false){
        bool before=suspended;suspended=true;
        try{
            using(FileDialog d=export?(FileDialog)new SaveFileDialog():new OpenFileDialog()){
                d.Filter=T.S("Leitschm 词库|*.json|全部文件|*.*");d.RestoreDirectory=true;
                if(export)d.FileName=(promptsOnly?"Leitschm-prompts-":"Leitschm-")+DateTime.Now.ToString("yyyyMMdd")+".json";
                try{
                    if(d.ShowDialog(this)!=DialogResult.OK)return;
                    if(export){
                        if(String.Equals(d.FileName,DataFile,StringComparison.OrdinalIgnoreCase)||String.Equals(d.FileName,DataFile+".bak",StringComparison.OrdinalIgnoreCase)){Warn(T.S("请另选一个备份文件名。"));return;}
                        db.Save(d.FileName,false,promptsOnly);Say(T.S("已导出"));
                    }else{
                        bool wasDirty=dirty;
                        var oldItems=new List<Entry>(db.Items);
                        var oldGroups=new List<string>(db.Groups);
                        int n=db.Merge(Library.Read(d.FileName));
                        if(!Persist()){db.Items=oldItems;db.Groups=oldGroups;dirty=wasDirty;return;}
                        Reload(false,null);Say(T.F("已导入 {0} 条",n));
                    }
                }catch(Exception ex){Warn(ex.Message);}
            }
        }finally{suspended=before;}
    }
    [STAThread]public static int Main(string[] args){
        T.En=T.SystemIsEnglish();
        Init();
#if CHECK
        if(args.Length==2&&args[0]=="--test")return Test(args[1]);
        if(args.Length==2&&args[0]=="--test-send")return TestSendE2E(args[1]);
        if(args.Length==1&&args[0]=="--receiver")return RunReceiver();
#endif
        bool created;
        using(var single=new Mutex(true,InstanceName(),out created)){
            if(!created){AllowSetForegroundWindow(uint.MaxValue);PostMessage((IntPtr)0xffff,WakeMessage,IntPtr.Zero,IntPtr.Zero);return 0;}
            try{
                Library db;
                if(File.Exists(DataFile)){
                    db=Library.Read(DataFile);
                    T.En=db.Lang=="en";SyncFont();
                    bool hasBuiltin=false;
                    for(int i=0;i<db.Items.Count;i++)if(!db.Items[i].Mine){hasBuiltin=true;break;}
                    if(hasBuiltin){
                        // A running older copy may have saved its cached phrases after the update.
                        var defaults=new Dictionary<string,Entry>();
                        foreach(bool en in new[]{false,true}){
                            var def=Library.Default(en).Items;
                            for(int i=0;i<def.Count;i++)defaults[def[i].Id]=def[i];
                        }
                        for(int i=0;i<db.Items.Count;i++){
                            var item=db.Items[i];
                            Entry original;
                            if(!item.Mine&&defaults.TryGetValue(item.Id,out original))item.Body=original.Body;
                        }
                    }
                }else db=Library.Default(T.En);
                Application.Run(new Window(db));return 0;
            }catch(Exception ex){
                MessageBox.Show(T.S("启动失败。若词库损坏，可将 Leitschm.json.bak 的副本恢复为 Leitschm.json。\r\n")+ex.Message,"Leitschm");return 1;
            }
        }
    }
}
}
