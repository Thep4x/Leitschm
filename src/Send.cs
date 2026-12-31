using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Leitschm {
public partial class Window {
    // Keep the external editor's caret alive when clicking buttons/lists while another app is active.
    // Normal WinForms mouse-down activates the parent form even after MA_NOACTIVATE.
    sealed class BackgroundClick:NativeWindow {
        const int WM_MOUSEACTIVATE=0x0021,WM_MOUSEMOVE=0x0200,WM_LBUTTONDOWN=0x0201,WM_LBUTTONUP=0x0202,WM_LBUTTONDBLCLK=0x0203,WM_CAPTURECHANGED=0x0215,MA_NOACTIVATE=3,HTCLIENT=1;
        readonly Control control;
        readonly Action<MouseEventArgs> pick;
        bool pressed;
        public BackgroundClick(Control c,Action<MouseEventArgs> select=null){
            control=c;pick=select;
            c.HandleCreated+=OnHandleCreated;
            c.HandleDestroyed+=OnHandleDestroyed;
            if(c.IsHandleCreated)AssignHandle(c.Handle);
        }
        void OnHandleCreated(object s,EventArgs e){AssignHandle(control.Handle);}
        void OnHandleDestroyed(object s,EventArgs e){ReleaseHandle();}
        static void InvokeControl(Control c){
            var button=c as Button;
            if(button!=null){button.PerformClick();return;}
            var check=c as CheckBox;
            if(check!=null)check.Checked=!check.Checked;
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==WM_CAPTURECHANGED)pressed=false;
            if(m.Msg==WM_MOUSEMOVE&&pressed&&((m.WParam.ToInt64()&1)==0)){ // WM_MOUSEMOVE without LBUTTON
                pressed=false;control.Capture=false;
            }
            if(m.Msg==WM_LBUTTONUP&&pressed){
                pressed=false;control.Capture=false;
                if(control.Enabled&&control.ClientRectangle.Contains(LParamPoint(m.LParam)))
                    InvokeControl(control);
                return;
            }
            if(m.Msg==WM_MOUSEACTIVATE||m.Msg==WM_LBUTTONDOWN||m.Msg==WM_LBUTTONDBLCLK){
                var form=control.FindForm() as Window;
                IntPtr foreground=GetForegroundWindow();
                if(form!=null&&foreground!=IntPtr.Zero&&foreground!=form.Handle){
                    if(m.Msg==WM_MOUSEACTIVATE){
                        long data=m.LParam.ToInt64();
                        int hit=(int)(data&0xffff);
                        int mouse=(int)((data>>16)&0xffff);
                        if(hit==HTCLIENT&&(mouse==WM_LBUTTONDOWN||mouse==WM_LBUTTONDBLCLK)){
                            form.RememberTarget(foreground);
                            m.Result=(IntPtr)MA_NOACTIVATE;return;
                        }
                    }else{
                        form.RememberTarget(foreground);
                        if(!control.Enabled)return;
                        if(pick==null){pressed=true;control.Capture=true;}
                        else{
                            var p=LParamPoint(m.LParam);
                            pick(new MouseEventArgs(MouseButtons.Left,m.Msg==WM_LBUTTONDBLCLK?2:1,p.X,p.Y,0));
                        }
                        return;
                    }
                }
            }
            base.WndProc(ref m);
        }
    }
    internal static Point LParamPoint(IntPtr lp){
        long v=lp.ToInt64();
        return new Point((short)(v&0xffff),(short)((v>>16)&0xffff));
    }

    const uint EVENT_SYSTEM_FOREGROUND=0x0003;
    const uint WINEVENT_OUTOFCONTEXT=0x0000;
    const uint WINEVENT_SKIPOWNPROCESS=0x0002;
    const uint GA_ROOT=2;
    const uint KEYEVENTF_EXTENDEDKEY=0x0001;
    const uint KEYEVENTF_KEYUP=0x0002;
    const uint PROCESS_QUERY_LIMITED_INFORMATION=0x1000;
    const uint TOKEN_QUERY=0x0008;
    const int TokenIntegrityLevel=25;
    const uint SECURITY_MANDATORY_MEDIUM_RID=0x2000;
    const uint SECURITY_MANDATORY_HIGH_RID=0x3000;

    delegate void WinEventProc(IntPtr hook,uint evt,IntPtr hwnd,int idObject,int idChild,uint thread,uint time);

    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll")]static extern IntPtr GetLastActivePopup(IntPtr h);
    [DllImport("user32.dll")]static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEventProc proc,uint pid,uint thread,uint flags);
    [DllImport("user32.dll")]static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")]static extern bool GetGUIThreadInfo(uint thread,ref GuiThreadInfo info);
    [StructLayout(LayoutKind.Sequential)]
    struct GuiThreadInfo {
        public int size,flags;
        public IntPtr active,focus,capture,menu,move,caret;
        public Rectangle caretRect;
    }
    [DllImport("user32.dll")]static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")]static extern uint SendInput(uint count,ref KeyInput key,int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder name,int length);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetWindowStyle(IntPtr h,int index);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr h,uint message,IntPtr w,string text,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll")]static extern uint MapVirtualKey(uint code,uint type);
    [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder name,ref int size);
    [DllImport("kernel32.dll")]static extern IntPtr GetCurrentProcess();
    [DllImport("advapi32.dll",SetLastError=true)]static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool GetTokenInformation(IntPtr token,int infoClass,IntPtr info,uint length,out uint returned);
    [DllImport("advapi32.dll")]static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);
    [DllImport("advapi32.dll")]static extern IntPtr GetSidSubAuthority(IntPtr sid,uint index);

    // Match native Win32 INPUT on both x86 (28 bytes) and x64 (40 bytes).
    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput { public int dx,dy; public uint data,flags,time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct KeybdInput { public ushort key,scan; public uint flags,time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit)]
    struct InputUnion { [FieldOffset(0)] public MouseInput mouse; [FieldOffset(0)] public KeybdInput keyboard; }
    [StructLayout(LayoutKind.Sequential)]
    struct KeyInput {
        public uint type;
        public InputUnion u;
        public static KeyInput Key(Keys key,bool up=false,bool extended=false){
            uint f=(extended?KEYEVENTF_EXTENDEDKEY:0u)|(up?KEYEVENTF_KEYUP:0u);
            return new KeyInput{
                type=1,
                u=new InputUnion{keyboard=new KeybdInput{key=(ushort)key,scan=(ushort)MapVirtualKey((uint)key,0),flags=f}}
            };
        }
    }

    struct InputTarget {
        public readonly IntPtr Window;
        public readonly uint Pid;
        public InputTarget(IntPtr window,uint pid){
            Window=window;Pid=pid;
        }
#if CHECK
        public bool Equals(InputTarget o){return Window==o.Window&&Pid==o.Pid;}
        public override bool Equals(object o){return o is InputTarget&&Equals((InputTarget)o);}
        public override int GetHashCode(){unchecked{return Window.GetHashCode()*31+(int)Pid;}}
        public static bool operator==(InputTarget a,InputTarget b){return a.Equals(b);}
        public static bool operator!=(InputTarget a,InputTarget b){return !a.Equals(b);}
#endif
        public bool Valid(){
            uint pid;
            return Window!=IntPtr.Zero&&IsWindow(Window)&&IsWindowVisible(Window)&&!IsIconic(Window)&&
                   GetWindowThreadProcessId(Window,out pid)!=0&&pid==Pid&&pid!=GetCurrentProcessId();
        }
        public IntPtr ActiveCandidate(){
            IntPtr popup=GetLastActivePopup(Window);
            if(popup!=IntPtr.Zero&&IsWindow(popup)&&IsWindowVisible(popup)&&IsWindowEnabled(popup))
                return popup;
            return Window;
        }
        public IntPtr MatchingForeground(){
            if(!Valid())return IntPtr.Zero;
            IntPtr front=GetForegroundWindow();
            if(front==IntPtr.Zero)return IntPtr.Zero;
            if(front==Window)return front;
            IntPtr popup=GetLastActivePopup(Window);
            if(popup!=IntPtr.Zero&&front==popup&&IsWindowVisible(popup))return front;
            return IntPtr.Zero;
        }
        public bool IsForeground(){
            return MatchingForeground()!=IntPtr.Zero;
        }
    }

    sealed class ClipboardSnapshot:IDisposable {
        public bool WasEmpty;
        public string Text;
        public string Html;
        public string Rtf;
        public string[] Files;
        public byte[] DropEffect;
        public Bitmap Image;
        public byte[] Png;
        public bool Empty {
            get{
                return !WasEmpty&&Text==null&&Html==null&&Rtf==null&&
                       (Files==null||Files.Length==0)&&Image==null&&Png==null;
            }
        }
        public void Dispose(){
            if(Image!=null){Image.Dispose();Image=null;}
        }
    }

    static readonly Keys[] NoModifiers=new Keys[0];
    static readonly Keys[] CtrlModifier=new[]{Keys.LControlKey};
    static readonly Keys[] CtrlShiftModifiers=new[]{Keys.LControlKey,Keys.LShiftKey};
    static readonly Keys[] ShiftModifier=new[]{Keys.LShiftKey};
    static readonly string[] TransientClipboardFormats={
        "ExcludeClipboardContentFromMonitorProcessing",
        "CanIncludeInClipboardHistory",
        "CanUploadToCloudClipboard"
    };
    static readonly string[] IgnoredClasses={
        "Shell_TrayWnd","Shell_SecondaryTrayWnd","NotifyIconOverflowWindow",
        "TopLevelWindowForOverflowXamlIsland","Progman","WorkerW",
        "XamlExplorerHostIslandWindow","MultitaskingViewFrame",
        "TaskSwitcherWnd","TaskSwitcherOverlayWnd","tooltips_class32","#32768"
    };
    static readonly string[] TerminalApps={
        "cmd","powershell","pwsh","windowsterminal","conhost",
        "mintty","alacritty","wezterm-gui","hyper"
    };
    static readonly string[] CtrlShiftVApps={"windowsterminal","alacritty","wezterm-gui","hyper"};
    static readonly uint SelfIntegrity=CurrentProcessIntegrity();
    static readonly StringBuilder classBuf=new StringBuilder(256);

    InputTarget? target;
    bool sending;
    IntPtr foregroundHook;
    WinEventProc foregroundHookProc;
    ClipboardSnapshot pendingRestore;
    uint pendingRestoreSeq;
    Timer restoreTimer=new Timer{Interval=650};
    Timer sendTimer=new Timer();

    enum SendPhase { Idle, RestorePoll, RestoreSettle, WaitModifiers, ClipboardSettle, ChordMod, ChordKeyDown, ChordKeyUp, WaitEnter }
    SendPhase sendPhase;
    InputTarget sendTarget;
    IntPtr sendActivate,sendWindow;
    uint sendPid,sendSeq;
    string sendText;
    bool sendAutoEnter,sendNative;
    PasteKind sendPasteMode;
    int sendStep;
    ClipboardSnapshot sendSnapshot;
    Keys[] chordMods;
    Keys chordKey;
    bool chordExt,chordForEnter,chordKeyDown;
    int chordIndex,heldCount;
    readonly Keys[] heldKeys=new Keys[2];

    void StartTargetTracking(){
        if(foregroundHook!=IntPtr.Zero)return;
        foregroundHookProc=OnForegroundChanged;
        foregroundHook=SetWinEventHook(EVENT_SYSTEM_FOREGROUND,EVENT_SYSTEM_FOREGROUND,IntPtr.Zero,
                                       foregroundHookProc,0,0,WINEVENT_OUTOFCONTEXT|WINEVENT_SKIPOWNPROCESS);
        RememberTarget(GetForegroundWindow());
    }
    void StopTargetTracking(){
        if(foregroundHook!=IntPtr.Zero){
            UnhookWinEvent(foregroundHook);
            foregroundHook=IntPtr.Zero;
        }
        foregroundHookProc=null;
    }
    void OnForegroundChanged(IntPtr hook,uint evt,IntPtr hwnd,int idObject,int idChild,uint thread,uint time){
        if(closing||IsDisposed||hwnd==IntPtr.Zero)return;
        RememberTarget(hwnd);
    }

    static bool HasWord(string[] list,string value){
        if(String.IsNullOrEmpty(value))return false;
        for(int i=0;i<list.Length;i++)if(String.Equals(list[i],value,StringComparison.OrdinalIgnoreCase))return true;
        return false;
    }
    static string ClassNameOf(IntPtr h){
        if(h==IntPtr.Zero)return "";
        classBuf.Length=0;
        return GetClassName(h,classBuf,classBuf.Capacity)>0?classBuf.ToString():"";
    }
    static bool IgnoredTargetClass(string cls){return HasWord(IgnoredClasses,cls);}
    static IntPtr NormalizeTarget(IntPtr h){
        if(h==IntPtr.Zero)return IntPtr.Zero;
        IntPtr root=GetAncestor(h,GA_ROOT);
        return root!=IntPtr.Zero?root:h;
    }
    void OnActivation(IntPtr state,IntPtr other){
        if(((long)state&0xffff)!=0)passiveOpen=false;
        // Keep the last valid external target across menus, dialogs, and focus restores.
        if(other!=IntPtr.Zero)RememberTarget(other);
    }
    void RememberTarget(IntPtr h){
        IntPtr root=NormalizeTarget(h);
        if(root==IntPtr.Zero||!IsWindow(root)||!IsWindowVisible(root)||IsIconic(root))return;
        uint pid;
        if(GetWindowThreadProcessId(root,out pid)==0||pid==0||pid==GetCurrentProcessId())return;
        if(target.HasValue&&target.Value.Window==root&&target.Value.Pid==pid)return;
        if(IgnoredTargetClass(ClassNameOf(root)))return;
        target=new InputTarget(root,pid);
    }

    static bool WindowActive(IntPtr hwnd,uint expectedPid){
        uint pid;
        return hwnd!=IntPtr.Zero&&GetForegroundWindow()==hwnd&&IsWindow(hwnd)&&IsWindowVisible(hwnd)&&
               !IsIconic(hwnd)&&GetWindowThreadProcessId(hwnd,out pid)!=0&&pid==expectedPid&&pid!=GetCurrentProcessId();
    }
    static bool ModifiersDown(){
        return GetAsyncKeyState(0x10)<0||GetAsyncKeyState(0x11)<0||GetAsyncKeyState(0x12)<0||
               GetAsyncKeyState(0x5B)<0||GetAsyncKeyState(0x5C)<0;
    }
    static bool Press(Keys key,bool up=false,bool extended=false){
        var input=KeyInput.Key(key,up,extended);
        return SendInput(1,ref input,Marshal.SizeOf(typeof(KeyInput)))==1;
    }

    static bool ReadTokenIntegrity(IntPtr token,out uint rid){
        rid=0;
        uint len=0;
        GetTokenInformation(token,TokenIntegrityLevel,IntPtr.Zero,0,out len);
        if(len==0)return false;
        IntPtr buf=Marshal.AllocHGlobal((int)len);
        try{
            if(!GetTokenInformation(token,TokenIntegrityLevel,buf,len,out len))return false;
            IntPtr sid=Marshal.ReadIntPtr(buf,0);
            if(sid==IntPtr.Zero)return false;
            IntPtr countPtr=GetSidSubAuthorityCount(sid);
            if(countPtr==IntPtr.Zero)return false;
            byte count=Marshal.ReadByte(countPtr);
            if(count==0)return false;
            IntPtr ridPtr=GetSidSubAuthority(sid,(uint)(count-1));
            if(ridPtr==IntPtr.Zero)return false;
            rid=unchecked((uint)Marshal.ReadInt32(ridPtr));
            return true;
        }finally{
            Marshal.FreeHGlobal(buf);
        }
    }
    static uint CurrentProcessIntegrity(){
        IntPtr token;
        if(!OpenProcessToken(GetCurrentProcess(),TOKEN_QUERY,out token))return SECURITY_MANDATORY_MEDIUM_RID;
        try{
            uint rid;
            return ReadTokenIntegrity(token,out rid)?rid:SECURITY_MANDATORY_MEDIUM_RID;
        }finally{
            CloseHandle(token);
        }
    }
    static void InspectProcess(uint pid,out bool blockedByUipi,out string appName){
        blockedByUipi=false;appName="";
        IntPtr proc=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,false,pid);
        if(proc==IntPtr.Zero){
            blockedByUipi=SelfIntegrity<SECURITY_MANDATORY_HIGH_RID&&Marshal.GetLastWin32Error()==5;
            return;
        }
        try{
            if(SelfIntegrity<SECURITY_MANDATORY_HIGH_RID){
                IntPtr token;
                if(!OpenProcessToken(proc,TOKEN_QUERY,out token)){
                    if(Marshal.GetLastWin32Error()==5){blockedByUipi=true;return;}
                }else{
                    try{
                        uint rid;
                        if(ReadTokenIntegrity(token,out rid)&&rid>SelfIntegrity){blockedByUipi=true;return;}
                    }finally{
                        CloseHandle(token);
                    }
                }
            }
            var sb=new StringBuilder(512);
            int size=sb.Capacity;
            if(QueryFullProcessImageName(proc,0,sb,ref size)&&size>0)
                appName=Path.GetFileNameWithoutExtension(sb.ToString());
        }finally{
            CloseHandle(proc);
        }
    }

    static bool NativeEditor(IntPtr focus){
        string cls=ClassNameOf(focus);
        if(cls.Length==0)return false;
        // WinForms wraps the original class, e.g. WindowsForms10.EDIT.app...
        if(cls.StartsWith("WINDOWSFORMS",StringComparison.OrdinalIgnoreCase)){
            int dot=cls.IndexOf('.');
            if(dot>=0){
                int next=cls.IndexOf('.',dot+1);
                cls=next>dot?cls.Substring(dot+1,next-dot-1):cls.Substring(dot+1);
            }
        }
        return String.Equals(cls,"EDIT",StringComparison.OrdinalIgnoreCase)||
               String.Equals(cls,"RICHEDIT",StringComparison.OrdinalIgnoreCase)||
               String.Equals(cls,"RICHEDIT20W",StringComparison.OrdinalIgnoreCase)||
               String.Equals(cls,"RICHEDIT50W",StringComparison.OrdinalIgnoreCase);
    }
    static bool IsReadOnlyEdit(IntPtr h){
        const int GWL_STYLE=-16,ES_READONLY=0x800;
        return (GetWindowStyle(h,GWL_STYLE)&ES_READONLY)!=0;
    }
    enum NativeEditKind { None, Writable, ReadOnly }
    static NativeEditKind InspectNativeEdit(IntPtr targetWindow,out IntPtr focus){
        focus=IntPtr.Zero;
        var info=new GuiThreadInfo{size=Marshal.SizeOf(typeof(GuiThreadInfo))};
        if(!GetGUIThreadInfo(0,ref info)||info.focus==IntPtr.Zero)return NativeEditKind.None;
        if(NormalizeTarget(info.focus)!=targetWindow)return NativeEditKind.None;
        if(!NativeEditor(info.focus))return NativeEditKind.None;
        if(IsReadOnlyEdit(info.focus))return NativeEditKind.ReadOnly;
        focus=info.focus;
        return NativeEditKind.Writable;
    }
    static bool InsertNative(IntPtr focus,string text){
        const uint EM_REPLACESEL=0xC2,SMTO_ABORTIFHUNG=2,SMTO_ERRORONEXIT=0x20;
        if(IsReadOnlyEdit(focus))return false;
        // Replace just the selection, with undo. Never retry on timeout:
        // a slow editor may already have inserted the text.
        IntPtr result;
        return SendMessageTimeout(focus,EM_REPLACESEL,(IntPtr)1,Entry.Lines(text),
                                  SMTO_ABORTIFHUNG|SMTO_ERRORONEXIT,700,out result)!=IntPtr.Zero;
    }

    enum PasteKind { CtrlV, CtrlShiftV, ShiftInsert }
    static bool Terminal(string app){return HasWord(TerminalApps,app);}
    static PasteKind PasteModeFor(string app){
        if(HasWord(CtrlShiftVApps,app))return PasteKind.CtrlShiftV;
        if(String.Equals(app,"mintty",StringComparison.OrdinalIgnoreCase))return PasteKind.ShiftInsert;
        return PasteKind.CtrlV;
    }

    const string PreferredDropEffectFormat="Preferred DropEffect";
    const string PngClipboardFormat="PNG";
    const int MaxSnapshotImagePixels=16000000;
    const int MaxSnapshotPngBytes=16*1024*1024;

    static byte[] ReadClipboardBytes(IDataObject data,string format,int maxBytes){
        if(!data.GetDataPresent(format,false))return null;
        var value=data.GetData(format,false);
        var stream=value as MemoryStream;
        if(stream!=null){
            if(stream.Length<=0||stream.Length>maxBytes)return null;
            return stream.ToArray();
        }
        var raw=value as byte[];
        if(raw!=null&&raw.Length>0&&raw.Length<=maxBytes)return (byte[])raw.Clone();
        return null;
    }
    static readonly byte[] ZeroDword={0,0,0,0};
    static readonly string[] SafeMetaFormats={
        "DataObjectAttributes","DataObjectAttributesRequiringElevation",
        "Clipboard Viewer Ignore","Chromium internal source URL",
        "ExcludeClipboardContentFromMonitorProcessing",
        "CanIncludeInClipboardHistory","CanUploadToCloudClipboard",
        "vscode-editor-data","VisualStudioEditorOperationsLineCutCopyClipboardTag",
        "MSDEVLineSelect",PreferredDropEffectFormat
    };
    static readonly string[] SafeTextFormats={
        DataFormats.UnicodeText,DataFormats.Text,DataFormats.OemText,
        "System.String","Locale",DataFormats.Html,DataFormats.Rtf,"text/html",
        "text/plain","text/plain;charset=utf-8","Rich Text Format Without Objects",
        "UniformResourceLocator","UniformResourceLocatorW",
        "text/x-moz-url","text/x-moz-url-data","text/x-moz-url-desc","text/x-moz-url-priv"
    };
    static readonly string[] SafeImageFormats={
        DataFormats.Bitmap,"System.Drawing.Bitmap",DataFormats.Dib,
        "Format17",PngClipboardFormat,"image/png","JFIF","image/jpeg","image/bmp",
        DataFormats.Html,"UniformResourceLocator","UniformResourceLocatorW"
    };
    static bool SafeFormat(string f,string[] allowed){
        return Array.IndexOf(allowed,f)>=0||Array.IndexOf(SafeMetaFormats,f)>=0;
    }
    static DataObject BuildTransientClipboardData(string text,ClipboardSnapshot snapshot){
        var data=new DataObject();
        if(text!=null){
            data.SetData(DataFormats.UnicodeText,true,text);
        }else if(snapshot!=null){
            if(snapshot.Text!=null)data.SetData(DataFormats.UnicodeText,true,snapshot.Text);
            if(snapshot.Html!=null)data.SetData(DataFormats.Html,false,snapshot.Html);
            if(snapshot.Rtf!=null)data.SetData(DataFormats.Rtf,false,snapshot.Rtf);
            if(snapshot.Files!=null&&snapshot.Files.Length>0){
                data.SetData(DataFormats.FileDrop,true,snapshot.Files);
                if(snapshot.DropEffect!=null)
                    data.SetData(PreferredDropEffectFormat,false,new MemoryStream(snapshot.DropEffect));
            }
            if(snapshot.Image!=null)data.SetData(DataFormats.Bitmap,true,snapshot.Image);
            if(snapshot.Png!=null)data.SetData(PngClipboardFormat,false,new MemoryStream(snapshot.Png));
        }
        // Keep temporary paste/restore writes out of Windows Clipboard History and Cloud Clipboard.
        for(int i=0;i<TransientClipboardFormats.Length;i++)
            data.SetData(TransientClipboardFormats[i],new MemoryStream(ZeroDword,false));
        return data;
    }
    static ClipboardSnapshot CaptureClipboard(IDataObject data=null){
        try{
            if(data==null)data=Clipboard.GetDataObject();
            if(data==null)return null;
            string[] formats=data.GetFormats(false);
            if(formats==null||formats.Length==0)return new ClipboardSnapshot{WasEmpty=true};
            if(data.GetDataPresent(DataFormats.FileDrop)){
                var files=data.GetData(DataFormats.FileDrop) as string[];
                if(files!=null&&files.Length>0)
                    return new ClipboardSnapshot{
                        Files=(string[])files.Clone(),
                        DropEffect=ReadClipboardBytes(data,PreferredDropEffectFormat,16)
                    };
            }
            if(data.GetDataPresent(DataFormats.Bitmap)||data.GetDataPresent(PngClipboardFormat,false)){
                bool safeImg=true;
                for(int i=0;i<formats.Length;i++){
                    if(!SafeFormat(formats[i],SafeImageFormats)){safeImg=false;break;}
                }
                if(safeImg){
                    byte[] png=ReadClipboardBytes(data,PngClipboardFormat,MaxSnapshotPngBytes);
                    Bitmap copy=null;
                    // When PNG is already captured, defer recreating CF_BITMAP until restore to avoid holding a large uncompressed Bitmap simultaneously.
                    if(png==null&&data.GetDataPresent(DataFormats.Bitmap)){
                        var img=data.GetData(DataFormats.Bitmap) as Image;
                        if(img!=null){
                            try{
                                if((long)img.Width*img.Height<=MaxSnapshotImagePixels)
                                    copy=new Bitmap(img);
                            }finally{img.Dispose();}
                        }
                    }
                    if(copy!=null||png!=null)return new ClipboardSnapshot{Image=copy,Png=png};
                }
            }
            if(data.GetDataPresent(DataFormats.UnicodeText)){
                // Skip snapshot if clipboard holds rich OLE objects (e.g. Excel ranges) to avoid delayed-render stalls.
                bool plain=true;
                for(int i=0;i<formats.Length;i++){
                    if(!SafeFormat(formats[i],SafeTextFormats)){plain=false;break;}
                }
                if(plain){
                    var text=data.GetData(DataFormats.UnicodeText) as string;
                    if(text!=null){
                        string html=data.GetDataPresent(DataFormats.Html,false)?data.GetData(DataFormats.Html,false) as string:null;
                        // WinForms reads the CF_HTML terminator back and appends one on write.
                        if(html!=null)html=html.TrimEnd('\0');
                        string rtf=data.GetDataPresent(DataFormats.Rtf,false)?data.GetData(DataFormats.Rtf,false) as string:null;
                        return new ClipboardSnapshot{Text=text,Html=html,Rtf=rtf};
                    }
                }
            }
        }catch(Exception){}
        return null;
    }
    static void ClearClipboard(uint? expectedSeq=null){
        for(int i=0;i<3;i++){
            if(expectedSeq.HasValue&&GetClipboardSequenceNumber()!=expectedSeq.Value)return;
            try{Clipboard.Clear();return;}
            catch(ExternalException){if(i<2)System.Threading.Thread.Sleep(30);}
        }
    }
    static void RestoreClipboardIfUnchanged(ClipboardSnapshot snapshot,uint expectedSeq){
        if(snapshot==null||snapshot.Empty||GetClipboardSequenceNumber()!=expectedSeq)return;
        Bitmap decoded=null;
        try{
            if(snapshot.WasEmpty)ClearClipboard(expectedSeq);
            else{
                if(snapshot.Image==null&&snapshot.Png!=null){
                    try{
                        using(var ms=new MemoryStream(snapshot.Png,false))
                        using(var img=Image.FromStream(ms,false,false))
                            if((long)img.Width*img.Height<=MaxSnapshotImagePixels)decoded=new Bitmap(img);
                    }catch(Exception){}
                    if(decoded!=null)snapshot.Image=decoded;
                }
                var data=BuildTransientClipboardData(null,snapshot);
                if(GetClipboardSequenceNumber()==expectedSeq)Clipboard.SetDataObject(data,true,3,30);
            }
        }catch(Exception){}
        finally{
            if(decoded!=null&&snapshot.Image==decoded)snapshot.Image=null;
            if(decoded!=null)decoded.Dispose();
        }
    }
    void ClearPendingClipboardRestore(){
        restoreTimer.Stop();
        if(pendingRestore!=null){pendingRestore.Dispose();pendingRestore=null;}
        pendingRestoreSeq=0;
    }
    void FlushPendingClipboardRestore(){
        restoreTimer.Stop();
        var snapshot=pendingRestore;
        uint expectedSeq=pendingRestoreSeq;
        pendingRestore=null;pendingRestoreSeq=0;
        if(snapshot!=null){
            try{RestoreClipboardIfUnchanged(snapshot,expectedSeq);}
            finally{snapshot.Dispose();}
        }
    }
    void ScheduleClipboardRestore(ClipboardSnapshot snapshot,uint expectedSeq){
        if(snapshot==null||snapshot.Empty){
            if(snapshot!=null)snapshot.Dispose();
            return;
        }
        ClearPendingClipboardRestore();
        pendingRestore=snapshot;
        pendingRestoreSeq=expectedSeq;
        restoreTimer.Start();
    }
    void OnRestoreTimerTick(object s,EventArgs e){if(!IsDisposed)FlushPendingClipboardRestore();}

    enum SendResult { Failed, Inserted, Stopped, Entered }
#if CHECK
    static SendResult DecideSendOutcome(bool writeOk,bool autoEnter,Func<bool> enter){
        if(!writeOk)return SendResult.Failed;
        if(!autoEnter)return SendResult.Inserted;
        return enter()?SendResult.Entered:SendResult.Stopped;
    }
    internal Exception TestLastSendError;
#endif
    void ScheduleSend(SendPhase phase,int delayMs){
        sendPhase=phase;
        sendTimer.Interval=delayMs;
        sendTimer.Start();
    }
    void ReleaseHeldKeys(){
        if(chordKeyDown){chordKeyDown=false;Press(chordKey,true,chordExt);}
        while(heldCount>0)Press(heldKeys[--heldCount],true);
    }
    void AbortSend(){
        sendTimer.Stop();
        sendPhase=SendPhase.Idle;
        ReleaseHeldKeys();
        if(sendSnapshot!=null){
            if(sendSeq!=0)RestoreClipboardIfUnchanged(sendSnapshot,sendSeq);
            sendSnapshot.Dispose();
            sendSnapshot=null;
        }
        sendSeq=0;sendText=null;
        sending=false;
    }
    bool SendWindowAlive(){
        return !closing&&Visible&&sendText==preview.Text&&
               sendWindow!=Handle&&WindowActive(sendWindow,sendPid);
    }
    bool SendReady(){return SendWindowAlive()&&!ModifiersDown();}
    bool ChordSafe(){
        // During paste chord we intentionally hold synthetic Ctrl/Shift, so do not check ModifiersDown.
        return chordForEnter?SendReady():(SendWindowAlive()&&sendSeq==GetClipboardSequenceNumber());
    }
    void SendText(){
        if(sending||closing||!Visible)return;
        string text=preview.Text;
        if(String.IsNullOrWhiteSpace(text))return;
        if(!target.HasValue){Say(T.S("先点输入框"));return;}
        sending=true;
#if CHECK
        TestLastSendError=null;
#endif
        sendTarget=target.Value;
        sendText=text;
        sendSnapshot=null;sendSeq=0;sendNative=false;
        try{
            if(!sendTarget.Valid()){if(!closing)Say(T.S("先点输入框"));AbortSend();return;}
            IntPtr matched=sendTarget.MatchingForeground();
            if(matched!=IntPtr.Zero){OnTargetReady(matched);return;}
            IntPtr front=GetForegroundWindow();
            if(front!=IntPtr.Zero&&front!=Handle){
                uint frontPid;
                bool own=GetWindowThreadProcessId(front,out frontPid)!=0&&frontPid==GetCurrentProcessId();
                if(!own&&!IgnoredTargetClass(ClassNameOf(front))){if(!closing)Say(T.S("先点输入框"));AbortSend();return;}
            }
            sendActivate=sendTarget.ActiveCandidate();
            AllowSetForegroundWindow(sendTarget.Pid);
            SetForegroundWindow(sendActivate);
            sendStep=0;
            ScheduleSend(SendPhase.RestorePoll,20);
        }catch(Exception ex){OnSendError(ex);}
    }
    void OnSendError(Exception ex){
#if CHECK
        TestLastSendError=ex;
#endif
        AbortSend();
        if(!closing&&!IsDisposed)Say(T.S("操作未完成"));
    }
    void OnTargetReady(IntPtr activeWindow){
        sendWindow=activeWindow;
        sendPid=sendTarget.Pid;
        uint resolvedPid;
        if(GetWindowThreadProcessId(activeWindow,out resolvedPid)!=0&&resolvedPid!=0)sendPid=resolvedPid;
        bool blocked;string appName;
        InspectProcess(sendPid,out blocked,out appName);
        if(blocked){Say(T.S("高权限窗口请复制"));AbortSend();return;}
        sendAutoEnter=db.AutoEnter&&!Terminal(appName);
        sendPasteMode=PasteModeFor(appName);
        sendStep=0;
        CheckModifiersAndWrite();
    }
    void CheckModifiersAndWrite(){
        if(ModifiersDown()&&sendStep<16){
            sendStep++;
            ScheduleSend(SendPhase.WaitModifiers,25);
            return;
        }
        if(closing||!Visible){AbortSend();return;}
        if(!SendReady()){Say(T.S("焦点或按键已变"));AbortSend();return;}

        IntPtr nativeFocus;
        var editKind=InspectNativeEdit(sendWindow,out nativeFocus);
        if(editKind==NativeEditKind.ReadOnly){Say(T.S("输入框只读"));AbortSend();return;}
        sendNative=editKind==NativeEditKind.Writable;
        if(sendNative){
            OnWriteFinished(SendReady()&&InsertNative(nativeFocus,sendText));
            return;
        }
        uint before=GetClipboardSequenceNumber();
        if(pendingRestore!=null&&before==pendingRestoreSeq){
            restoreTimer.Stop();
            sendSnapshot=pendingRestore;sendSeq=before;
            pendingRestore=null;pendingRestoreSeq=0;
        }else{
            ClearPendingClipboardRestore();
            sendSnapshot=CaptureClipboard();
        }
        BeginPaste(before);
    }
    void BeginPaste(uint before){
        if(sendSnapshot==null||sendSnapshot.Empty){Say(T.S("无法备份剪贴板"));AbortSend();return;}
        try{
            var data=BuildTransientClipboardData(Entry.Lines(sendText),null);
            if(!SendReady()||before!=GetClipboardSequenceNumber()){Say(T.S("操作已取消"));AbortSend();return;}
            Clipboard.SetDataObject(data,true,5,40);
        }catch(ExternalException){Say(T.S("剪贴板忙"));AbortSend();return;}
        sendSeq=GetClipboardSequenceNumber();
        ScheduleSend(SendPhase.ClipboardSettle,35);
    }
    void StartChord(Keys[] modifiers,Keys key,bool extendedKey,bool forEnter){
        chordMods=modifiers;chordKey=key;chordExt=extendedKey;chordForEnter=forEnter;
        chordIndex=0;heldCount=0;chordKeyDown=false;
        StepChord();
    }
    void StepChord(){
        if(chordIndex<chordMods.Length){
            if(!ChordSafe()||!Press(chordMods[chordIndex])){FinishChord(false);return;}
            heldKeys[heldCount++]=chordMods[chordIndex++];
            ScheduleSend(SendPhase.ChordMod,15);
            return;
        }
        if(!ChordSafe()||!Press(chordKey,false,chordExt)){FinishChord(false);return;}
        chordKeyDown=true;
        ScheduleSend(SendPhase.ChordKeyDown,15);
    }
    void FinishChord(bool ok){
        ReleaseHeldKeys();
        if(chordForEnter)FinishSend(ok?SendResult.Entered:SendResult.Stopped);
        else OnWriteFinished(ok);
    }
    void OnWriteFinished(bool ok){
        if(!ok){FinishSend(SendResult.Failed);return;}
        if(!sendAutoEnter){FinishSend(SendResult.Inserted);return;}
        ScheduleSend(SendPhase.WaitEnter,200);
    }
    void FinishSend(SendResult result){
        if(result==SendResult.Failed){
            if(!closing&&Visible)Say(T.S("写入失败，请复制"));
            AbortSend();
            return;
        }
        if(!sendNative&&sendSnapshot!=null&&!closing&&!IsDisposed){
            var handoff=sendSnapshot;sendSnapshot=null;
            ScheduleClipboardRestore(handoff,sendSeq);
        }
        bool wasNative=sendNative;
        AbortSend();
        if(closing||!Visible)return;
        RecordUse(null);
        if(result==SendResult.Stopped){Say(T.S("未按回车"));return;}
        Say(result==SendResult.Entered?T.S("已按回车"):wasNative?T.S("已写入"):T.S("已粘贴"));
        if(db.AfterCopy&&!db.Pin)Collapse();
    }
    void OnSendTick(object s,EventArgs e){
        sendTimer.Stop();
        var phase=sendPhase;
        sendPhase=SendPhase.Idle;
        if(!sending)return;
        try{
            switch(phase){
                case SendPhase.RestorePoll:{
                    if(closing||!Visible){AbortSend();return;}
                    IntPtr active=sendTarget.MatchingForeground();
                    if(active!=IntPtr.Zero){
                        sendWindow=active;
                        // Allow Chromium/Electron/WebView2/XAML renderers to settle internal caret focus.
                        ScheduleSend(SendPhase.RestoreSettle,70);
                        return;
                    }
                    if(sendStep==5&&GetForegroundWindow()==Handle){
                        AllowSetForegroundWindow(sendTarget.Pid);
                        SetForegroundWindow(sendActivate);
                    }
                    if(++sendStep>=20){if(!closing)Say(T.S("先点输入框"));AbortSend();return;}
                    ScheduleSend(SendPhase.RestorePoll,20);
                    return;
                }
                case SendPhase.RestoreSettle:{
                    if(closing||!Visible){AbortSend();return;}
                    if(GetForegroundWindow()!=sendWindow){
                        Say(T.S("先点输入框"));
                        AbortSend();
                        return;
                    }
                    OnTargetReady(sendWindow);
                    return;
                }
                case SendPhase.WaitModifiers:
                    CheckModifiersAndWrite();
                    return;
                case SendPhase.ClipboardSettle:{
                    if(closing||!Visible){AbortSend();return;}
                    if(!SendReady()||sendSeq!=GetClipboardSequenceNumber()){Say(T.S("焦点或按键已变"));AbortSend();return;}
                    if(sendPasteMode==PasteKind.CtrlShiftV)StartChord(CtrlShiftModifiers,Keys.V,false,false);
                    else if(sendPasteMode==PasteKind.ShiftInsert)StartChord(ShiftModifier,Keys.Insert,true,false);
                    else StartChord(CtrlModifier,Keys.V,false,false);
                    return;
                }
                case SendPhase.ChordMod:
                    StepChord();
                    return;
                case SendPhase.ChordKeyDown:
                    if(chordKeyDown){chordKeyDown=false;Press(chordKey,true,chordExt);}
                    ScheduleSend(SendPhase.ChordKeyUp,15);
                    return;
                case SendPhase.ChordKeyUp:
                    FinishChord(true);
                    return;
                case SendPhase.WaitEnter:
                    if(closing||!Visible){AbortSend();return;}
                    if(!db.AutoEnter){FinishSend(SendResult.Stopped);return;}
                    StartChord(NoModifiers,Keys.Enter,false,true);
                    return;
            }
        }catch(Exception ex){OnSendError(ex);}
    }
}
}
