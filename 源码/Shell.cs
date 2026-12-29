using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Linq;
using Timer=System.Windows.Forms.Timer;

namespace Leitschm {
public partial class Window {
    [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint RegisterWindowMessage(string id);
    [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,uint id,IntPtr w,IntPtr l);
    public static readonly string DataFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Leitschm.json");
    static string InstanceName(){
        uint n=2166136261;foreach(var c in DataFile.ToUpperInvariant()){n=unchecked((n^c)*16777619);}
        return "Leitschm_8DC1DF_"+n;
    }
    static readonly uint WakeMessage=RegisterWindowMessage(InstanceName());
    static readonly uint[] HotKeys={(uint)Keys.Q,(uint)Keys.P,(uint)Keys.Space};
    static readonly string[] HotNames={"Ctrl+Alt+Q","Ctrl+Alt+P","Ctrl+Alt+Space","关闭"};
    static readonly string[] Joiners={"\r\n","\r\n\r\n"," ",""};
    static readonly string[] JoinNames={"换行","空一行","空格","连续"};
    Timer delay=new Timer{Interval=550};
    Rail rail;
    NotifyIcon tray;
    bool closing,registered,dirty,suspended;
    string HotName(){return HotNames[db.Hot];}
    void SetHot(){
        if(registered)UnregisterHotKey(Handle,29);
        registered=db.Hot!=3&&RegisterHotKey(Handle,29,0x4003,HotKeys[db.Hot]);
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
    void StartShell(){
        var a=Screen.FromPoint(Cursor.Position).WorkingArea;
        Size=new Size(U(Clamp(db.W,370,3000)),U(Clamp(db.H,410,3000)));
        Location=db.X==-100000?new Point(a.Right-Width-U(18),a.Bottom-Height-U(18)):new Point(db.X,db.Y);
        Fit();
        rail=new Rail{ByHover=db.Hover};
        rail.BeforeActivate=()=>RememberTarget(GetForegroundWindow());
        rail.Wake+=HoverPanel;
        var railHandle=rail.Handle;
        rail.Placed+=PlaceFromButton;
        rail.ContextMenu=TrayMenu(false);
        rail.FormClosing+=(s,e)=>{if(!closing&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;rail.Hide();}};
        tray=new NotifyIcon{Icon=Icon,Text="Leitschm",Visible=true};
        tray.ContextMenu=TrayMenu(true);
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)OpenPanel();};
        ResizeEnd+=(s,e)=>{
            var area=Screen.FromRectangle(Bounds).WorkingArea;int y=Top;
            draggedPosition=null;
            if(Math.Abs(y-area.Top)<U(16))y=area.Top;
            if(Math.Abs(y+Height-area.Bottom)<U(16))y=area.Bottom-Height;
            if(y!=Top)Top=y;
            Fit();Remember();
        };
        fallback.Tick+=Poll;VisibleChanged+=(s,e)=>{if(!closing)Watch();};
        delay.Tick+=(s,e)=>{delay.Stop();if(dirty)Persist();};
        Shown+=(s,e)=>{SetHot();StartTargetTracking();};
        FormClosing+=(s,e)=>{
            bool userClose=e.CloseReason==CloseReason.UserClosing;
            if(!closing&&userClose){e.Cancel=true;Hide();return;}
            closing=true;
            FlushPendingClipboardRestore();
            if(dirty&&!Persist(!userClose)&&userClose){closing=false;e.Cancel=true;OpenPanel();return;}
            StopTargetTracking();Watch();if(registered)UnregisterHotKey(Handle,29);
            if(tray!=null){tray.Visible=false;if(tray.ContextMenu!=null)tray.ContextMenu.Dispose();tray.Dispose();tray=null;}
            if(rail!=null){if(rail.ContextMenu!=null)rail.ContextMenu.Dispose();rail.Dispose();rail=null;}
        };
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
    bool Persist(bool quiet=false){
        delay.Stop();dirty=true;
#if CHECK
        if(TestPersistHook!=null){
            if(TestPersistHook()){dirty=false;return true;}
            return false;
        }
#endif
        try{db.Save(DataFile,true);dirty=false;return true;}
        catch(Exception ex){if(!quiet)Warn("词库未保存，请检查程序目录的写入权限。\r\n"+ex.Message);return false;}
    }
    void HoverPanel(){
        if(closing||suspended)return;
        RememberTarget(GetForegroundWindow());
        rail.Hide();Fit();hovering=true;
        try{Show();SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,0x13);}finally{hovering=false;}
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
        if(Visible&&(ContainsFocus||passiveOpen&&target!=null&&target.IsForeground())){Collapse();return;}
        HoverPanel();
    }
    bool passiveOpen;
    protected override void Collapse(){
        if(suspended||closing||rail==null)return;
        passiveOpen=false;
        rail.Location=ButtonPosition(Screen.FromRectangle(Bounds).WorkingArea);
        rail.BlockHover=rail.Bounds.Contains(Cursor.Position);
        suspended=true;Hide();rail.Show();suspended=false;
    }
    Point? draggedPosition;
    Point RailOffset {get{return new Point(mini.Left-(rail.Width-mini.Width)/2,mini.Top-(rail.Height-mini.Height)/2);}}
    Point ButtonPosition(Rectangle a){
        int x=Left<=a.Left?a.Left:Right>=a.Right?a.Right-rail.Width:Left+RailOffset.X;
        var p=draggedPosition??new Point(x,Top+RailOffset.Y);
        return new Point(Clamp(p.X,a.Left,a.Right-rail.Width),Clamp(p.Y,a.Top,a.Bottom-rail.Height));
    }
    void PlaceFromButton(){
        var a=Screen.FromRectangle(rail.Bounds).WorkingArea;
        int x=Clamp(rail.Left,a.Left,a.Right-rail.Width),y=Clamp(rail.Top,a.Top,a.Bottom-rail.Height);
        rail.Location=new Point(x,y);
        draggedPosition=rail.Location;
        Location=new Point(Clamp(x-RailOffset.X,a.Left,a.Right-Width),Clamp(y-RailOffset.Y,a.Top,a.Bottom-Height));
        Remember();
    }
    void Quit(){
        int pending=drafts.Count+(shown!=null&&changed?1:0);
        if(pending>0&&!Ask("还有 "+pending+" 条正文未保存，放弃改动并退出吗？")){
            BeginInvoke((Action)(()=>{OpenPanel();ReviewDraft();}));return;
        }
        closing=true;Close();
    }
    T Suspend<T>(Func<T> action){
        bool before=suspended;suspended=true;
        try{return action();}finally{suspended=before;}
    }
    void Suspend(Action action){Suspend(()=>{action();return 0;});}
    void DeferDispose(IDisposable d){
        if(!IsDisposed&&IsHandleCreated)BeginInvoke((Action)d.Dispose);
        else d.Dispose();
    }
    DialogResult OpenDialog(Form d){return Suspend(()=>d.ShowDialog(this));}
    bool Ask(string msg){return Suspend(()=>Confirm(this,msg));}
    void Warn(string msg){Suspend(()=>MessageBox.Show(this,msg,"Leitschm",MessageBoxButtons.OK,MessageBoxIcon.Exclamation));}
    void Popup(ContextMenu m,Control c,Point p){
        Suspend(()=>{
            try{m.Show(c,p);}finally{DeferDispose(m);}
        });
    }
    ContextMenu TrayMenu(bool canCollapse){
        var m=new ContextMenu();m.MenuItems.Add("打开 Leitschm",(s,e)=>OpenPanel());
        if(canCollapse)m.MenuItems.Add("收起",(s,e)=>Collapse());
        m.MenuItems.Add("-");
        m.MenuItems.Add("退出",(s,e)=>Quit());
        return m;
    }
    void Options(){
        var m=new ContextMenu();
        Action<string,bool,Action> option=(label,on,change)=>{
            var item=m.MenuItems.Add(label,(s,e)=>{change();Persist();});item.Checked=on;
        };
        option("复制后收起",db.AfterCopy,()=>db.AfterCopy=!db.AfterCopy);
        option("写入后自动按回车",db.AutoEnter,()=>{db.AutoEnter=!db.AutoEnter;UpdateSendTip();});
        var hk=m.MenuItems.Add("唤出快捷键");
        for(int j=0;j<HotNames.Length;j++){
            int i=j;hk.MenuItems.Add(HotNames[i],(s,e)=>{
                int old=db.Hot;db.Hot=i;SetHot();
                if(i!=3&&!registered){db.Hot=old;SetHot();Say("快捷键不可用");}
                else Persist();
            }).Checked=db.Hot==i;
        }
        var join=m.MenuItems.Add("组合分隔");
        for(int j=0;j<Joiners.Length;j++){
            string v=Joiners[j];
            join.MenuItems.Add(JoinNames[j],(s,e)=>{
                if(db.Joiner==v)return;
                db.Joiner=v;if(picked.Count>1)RefreshBody();Persist();
            }).Checked=db.Joiner==v;
        }
        m.MenuItems.Add("-");
        m.MenuItems.Add("导入合并…",(s,e)=>Transfer(false));
        m.MenuItems.Add("导出词库…",(s,e)=>Transfer(true));
        m.MenuItems.Add("-");m.MenuItems.Add("退出",(s,e)=>Quit());
        Popup(m,optionsButton,new Point(0,optionsButton.Height));
    }
    void Transfer(bool export){
        Suspend(()=>{
            using(FileDialog d=export?(FileDialog)new SaveFileDialog():new OpenFileDialog()){
                d.Filter="Leitschm 词库|*.json|全部文件|*.*";d.RestoreDirectory=true;
                if(export)d.FileName="Leitschm-"+DateTime.Now.ToString("yyyyMMdd")+".json";
                try{
                    if(d.ShowDialog(this)!=DialogResult.OK)return;
                    if(export){
                        if(String.Equals(d.FileName,DataFile,StringComparison.OrdinalIgnoreCase)){Warn("请另选一个备份文件名。");return;}
                        db.Save(d.FileName,false);Say("已导出");
                    }else{
                        bool wasDirty=dirty;
                        var oldItems=new List<Entry>(db.Items);
                        var oldGroups=new List<string>(db.Groups);
                        int n=db.Merge(Library.Read(d.FileName));
                        if(!Persist()){db.Items=oldItems;db.Groups=oldGroups;dirty=wasDirty;return;}
                        Reload(false,null);Say("已导入 "+n+" 条");
                    }
                }catch(Exception ex){Warn(ex.Message);}
            }
        });
    }
    [STAThread]public static int Main(string[] args){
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
                var db=Library.Default();
                if(File.Exists(DataFile)){
                    // A running older copy may have saved its cached phrases after the update.
                    var defaults=db.Items.ToDictionary(p=>p.Id);
                    db=Library.Read(DataFile);
                    foreach(var item in db.Items){
                        Entry original;
                        if(!item.Mine&&defaults.TryGetValue(item.Id,out original))item.Body=original.Body;
                    }
                }
                Application.Run(new Window(db));return 0;
            }catch(Exception ex){
                MessageBox.Show("启动失败。若词库损坏，可将 Leitschm.json.bak 的副本恢复为 Leitschm.json。\r\n"+ex.Message,"Leitschm");return 1;
            }
        }
    }
}
}
