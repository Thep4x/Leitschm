using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Leitschm {
public partial class Window {
    // Keep the external editor's caret alive when clicking buttons/lists while another app is active.
    // Normal WinForms mouse-down activates the parent form even after MA_NOACTIVATE.
    sealed class BackgroundClick:NativeWindow {
        readonly Control control;
        readonly Action<MouseEventArgs> pick;
        bool pressed;
        public BackgroundClick(Control c,Action<MouseEventArgs> select=null){
            control=c;pick=select;
            c.HandleCreated+=(s,e)=>AssignHandle(c.Handle);
            c.HandleDestroyed+=(s,e)=>ReleaseHandle();
            if(c.IsHandleCreated)AssignHandle(c.Handle);
        }
        static void InvokeControl(Control c){
            var button=c as Button;
            if(button!=null){button.PerformClick();return;}
            var check=c as CheckBox;
            if(check!=null)check.Checked=!check.Checked;
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x215)pressed=false; // WM_CAPTURECHANGED
            if(m.Msg==0x200&&pressed&&((m.WParam.ToInt64()&1)==0)){ // WM_MOUSEMOVE without LBUTTON
                pressed=false;control.Capture=false;
            }
            if(m.Msg==0x202&&pressed){ // WM_LBUTTONUP
                pressed=false;control.Capture=false;
                if(control.Enabled&&control.ClientRectangle.Contains(LParamPoint(m.LParam)))
                    InvokeControl(control);
                return;
            }
            if(m.Msg==0x21||m.Msg==0x201||m.Msg==0x203){
                var form=control.FindForm() as Window;
                IntPtr foreground=GetForegroundWindow();
                if(form!=null&&foreground!=IntPtr.Zero&&foreground!=form.Handle){
                    if(m.Msg==0x21){
                        long data=m.LParam.ToInt64();
                        int hit=(int)(data&0xffff);
                        int mouse=(int)((data>>16)&0xffff);
                        if(hit==1&&(mouse==0x201||mouse==0x203)){
                            form.RememberTarget(foreground);
                            m.Result=(IntPtr)3;return; // MA_NOACTIVATE
                        }
                    }else{
                        form.RememberTarget(foreground);
                        if(!control.Enabled)return;
                        if(pick==null){pressed=true;control.Capture=true;}
                        else{
                            var p=LParamPoint(m.LParam);
                            pick(new MouseEventArgs(MouseButtons.Left,m.Msg==0x203?2:1,p.X,p.Y,0));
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

    sealed class InputTarget {
        public readonly IntPtr Window;
        public readonly uint Pid;
        public InputTarget(IntPtr window,uint pid){
            Window=window;Pid=pid;
        }
        public bool Valid(){
            uint pid;
            return Window!=IntPtr.Zero&&IsWindow(Window)&&IsWindowVisible(Window)&&!IsIconic(Window)&&
                   GetWindowThreadProcessId(Window,out pid)!=0&&pid==Pid&&pid!=GetCurrentProcessId();
        }
        public bool IsForeground(){
            if(!Valid())return false;
            IntPtr front=GetForegroundWindow();
            if(front==IntPtr.Zero)return false;
            if(front==Window)return true;
            uint pid;
            return GetWindowThreadProcessId(front,out pid)!=0&&pid==Pid;
        }
    }

    sealed class ClipboardSnapshot {
        public string Text;
        public string[] Files;
        public bool Empty { get { return Text==null&&Files==null; } }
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
    static readonly uint SelfIntegrity=CurrentProcessIntegrity();

    InputTarget target;
    bool sending;
    IntPtr foregroundHook;
    WinEventProc foregroundHookProc;
    ClipboardSnapshot pendingRestore;
    uint pendingRestoreSeq;
    int restoreToken;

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
        if(!closing&&!IsDisposed&&hwnd!=IntPtr.Zero)RememberTarget(hwnd);
    }

    static string ClassNameOf(IntPtr h){
        var name=new StringBuilder(256);
        return h!=IntPtr.Zero&&GetClassName(h,name,name.Capacity)>0?name.ToString():"";
    }
    static bool IgnoredTargetClass(string cls){
        if(String.IsNullOrEmpty(cls))return false;
        switch(cls.ToUpperInvariant()){
            case "SHELL_TRAYWND":
            case "SHELL_SECONDARYTRAYWND":
            case "NOTIFYICONOVERFLOWWINDOW":
            case "TOPLEVELWINDOWFOROVERFLOWXAMLISLAND":
            case "PROGMAN":
            case "WORKERW":
            case "XAMLEXPLORERHOSTISLANDWINDOW":
            case "MULTITASKINGVIEWFRAME":
            case "TASKSWITCHERWND":
            case "TASKSWITCHEROVERLAYWND":
            case "TOOLTIPS_CLASS32":
            case "#32768":
                return true;
        }
        return false;
    }
    static IntPtr NormalizeTarget(IntPtr h){
        if(h==IntPtr.Zero)return IntPtr.Zero;
        IntPtr root=GetAncestor(h,GA_ROOT);
        return root!=IntPtr.Zero?root:h;
    }
    static bool IsUsableTarget(IntPtr h,out IntPtr root,out uint pid){
        root=NormalizeTarget(h);
        pid=0;
        if(root==IntPtr.Zero||!IsWindow(root)||!IsWindowVisible(root)||IsIconic(root))return false;
        if(GetWindowThreadProcessId(root,out pid)==0||pid==0||pid==GetCurrentProcessId())return false;
        return !IgnoredTargetClass(ClassNameOf(root));
    }
    void OnActivation(IntPtr state,IntPtr other){
        if(((long)state&0xffff)!=0){
            passiveOpen=false;
        }
        // Keep the last valid external target across menus, dialogs, and focus restores.
        if(other!=IntPtr.Zero)RememberTarget(other);
    }
    void RememberTarget(IntPtr h){
        IntPtr root;uint pid;
        if(!IsUsableTarget(h,out root,out pid))return;
        if(target!=null&&target.Window==root&&target.Pid==pid)return;
        target=new InputTarget(root,pid);
    }

    async Task<bool> RestoreForeground(InputTarget to){
        if(to==null||!to.Valid())return false;
        if(to.IsForeground())return true;
        IntPtr front=GetForegroundWindow();
        if(front!=IntPtr.Zero&&front!=Handle){
            uint frontPid;
            bool own=GetWindowThreadProcessId(front,out frontPid)!=0&&frontPid==GetCurrentProcessId();
            if(!own&&!IgnoredTargetClass(ClassNameOf(front)))return false;
        }
        IntPtr activate=GetLastActivePopup(to.Window);
        if(activate==IntPtr.Zero||!IsWindowVisible(activate)||!IsWindowEnabled(activate))activate=to.Window;
        AllowSetForegroundWindow(to.Pid);
        SetForegroundWindow(activate);
        for(int i=0;i<20;i++){
            await Task.Delay(20);
            if(closing||!Visible)return false;
            if(to.IsForeground()){
                // Allow Chromium/Electron/WebView2/XAML renderers to settle internal caret focus.
                await Task.Delay(70);
                return !closing&&Visible&&to.IsForeground();
            }
            if(i==5&&GetForegroundWindow()==Handle){
                AllowSetForegroundWindow(to.Pid);
                SetForegroundWindow(activate);
            }
        }
        return false;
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
        string cls=ClassNameOf(focus).ToUpperInvariant();
        if(cls.Length==0)return false;
        // WinForms wraps the original class, e.g. WindowsForms10.EDIT.app...
        if(cls.StartsWith("WINDOWSFORMS",StringComparison.Ordinal)&&cls.Contains("."))cls=cls.Split('.')[1];
        return cls=="EDIT"||cls=="RICHEDIT"||cls=="RICHEDIT20W"||cls=="RICHEDIT50W";
    }
    static bool IsReadOnlyEdit(IntPtr h){
        const int GWL_STYLE=-16,ES_READONLY=0x800;
        return (GetWindowStyle(h,GWL_STYLE)&ES_READONLY)!=0;
    }
    static IntPtr FocusedNativeEdit(IntPtr targetWindow){
        var info=new GuiThreadInfo{size=Marshal.SizeOf(typeof(GuiThreadInfo))};
        if(!GetGUIThreadInfo(0,ref info)||info.focus==IntPtr.Zero)return IntPtr.Zero;
        if(NormalizeTarget(info.focus)!=targetWindow)return IntPtr.Zero;
        if(!NativeEditor(info.focus)||IsReadOnlyEdit(info.focus))return IntPtr.Zero;
        return info.focus;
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
    static bool Terminal(string app){
        if(String.IsNullOrEmpty(app))return false;
        switch(app.ToLowerInvariant()){
            case "cmd":
            case "powershell":
            case "pwsh":
            case "windowsterminal":
            case "conhost":
            case "mintty":
            case "alacritty":
            case "wezterm-gui":
            case "hyper":
                return true;
        }
        return false;
    }
    static PasteKind PasteModeFor(string app){
        if(String.IsNullOrEmpty(app))return PasteKind.CtrlV;
        switch(app.ToLowerInvariant()){
            case "windowsterminal":
            case "alacritty":
            case "wezterm-gui":
            case "hyper":
                return PasteKind.CtrlShiftV;
            case "mintty":
                return PasteKind.ShiftInsert;
            default:
                return PasteKind.CtrlV;
        }
    }

    static async Task<bool> SendChord(Keys[] modifiers,Keys key,bool extendedKey,Func<bool> stillValid){
        var held=new List<Keys>(modifiers.Length);
        try{
            for(int i=0;i<modifiers.Length;i++){
                if(!stillValid())return false;
                if(!Press(modifiers[i]))return false;
                held.Add(modifiers[i]);
                await Task.Delay(15);
            }
            if(!stillValid())return false;
            if(!Press(key,false,extendedKey))return false;
            await Task.Delay(15);
            Press(key,true,extendedKey);
            await Task.Delay(15);
            return true;
        }finally{
            for(int i=held.Count-1;i>=0;i--)Press(held[i],true);
        }
    }
    static Task<bool> SendPaste(PasteKind mode,Func<bool> stillValid){
        switch(mode){
            case PasteKind.CtrlShiftV:return SendChord(CtrlShiftModifiers,Keys.V,false,stillValid);
            case PasteKind.ShiftInsert:return SendChord(ShiftModifier,Keys.Insert,true,stillValid);
            default:return SendChord(CtrlModifier,Keys.V,false,stillValid);
        }
    }
    static Task<bool> SendEnter(Func<bool> stillValid){
        return SendChord(NoModifiers,Keys.Enter,false,stillValid);
    }

    static DataObject BuildTransientClipboardData(string text,string[] files){
        var data=new DataObject();
        if(text!=null)data.SetData(DataFormats.UnicodeText,true,text);
        if(files!=null&&files.Length>0)data.SetData(DataFormats.FileDrop,true,files);
        // Keep temporary paste/restore writes out of Windows Clipboard History and Cloud Clipboard.
        for(int i=0;i<TransientClipboardFormats.Length;i++)
            data.SetData(TransientClipboardFormats[i],new MemoryStream(new byte[]{0,0,0,0}));
        return data;
    }
    static ClipboardSnapshot CaptureClipboard(){
        try{
            var data=Clipboard.GetDataObject();
            if(data==null)return null;
            if(data.GetDataPresent(DataFormats.FileDrop)){
                var files=data.GetData(DataFormats.FileDrop) as string[];
                if(files!=null&&files.Length>0)return new ClipboardSnapshot{Files=(string[])files.Clone()};
            }
            if(data.GetDataPresent(DataFormats.UnicodeText)){
                // Skip snapshot if clipboard holds rich OLE objects (e.g. Excel ranges) to avoid delayed-render stalls.
                string[] formats=data.GetFormats(false);
                bool plain=true;
                for(int i=0;i<formats.Length;i++){
                    string f=formats[i];
                    if(f==DataFormats.UnicodeText||f==DataFormats.Text||f==DataFormats.OemText||
                       f=="System.String"||f=="Locale"||f==DataFormats.Html||f==DataFormats.Rtf||
                       Array.IndexOf(TransientClipboardFormats,f)>=0)continue;
                    plain=false;break;
                }
                if(plain){
                    var text=data.GetData(DataFormats.UnicodeText) as string;
                    if(text!=null)return new ClipboardSnapshot{Text=text};
                }
            }
        }catch(Exception){}
        return null;
    }
    static void RestoreClipboardIfUnchanged(ClipboardSnapshot snapshot,uint expectedSeq){
        if(snapshot==null||snapshot.Empty||GetClipboardSequenceNumber()!=expectedSeq)return;
        try{
            Clipboard.SetDataObject(BuildTransientClipboardData(snapshot.Text,snapshot.Files),true,3,30);
        }catch(Exception){}
    }
    async void ScheduleClipboardRestore(ClipboardSnapshot snapshot,uint expectedSeq){
        if(snapshot==null||snapshot.Empty)return;
        int token=++restoreToken;
        pendingRestore=snapshot;
        pendingRestoreSeq=expectedSeq;
        await Task.Delay(350);
        if(token!=restoreToken||closing||IsDisposed)return;
        RestoreClipboardIfUnchanged(snapshot,expectedSeq);
        if(token==restoreToken){pendingRestore=null;pendingRestoreSeq=0;}
    }

    enum SendResult { Failed, Inserted, Stopped, Entered }
    static async Task<SendResult> WriteThenEnter(bool autoEnter,Func<Task<bool>> write,Func<Task<bool>> enter){
        if(!await write())return SendResult.Failed;
        if(!autoEnter)return SendResult.Inserted;
        await Task.Delay(200);
        return await enter()?SendResult.Entered:SendResult.Stopped;
    }

    async void SendText(){
        if(sending||closing||!Visible)return;
        string text=preview.Text;
        if(String.IsNullOrWhiteSpace(text))return;
        var to=target;
        sending=true;
        try{
            if(!await RestoreForeground(to)){if(!closing)Say("先点输入框");return;}
            bool blocked;string appName;
            InspectProcess(to.Pid,out blocked,out appName);
            if(blocked){Say("高权限窗口请复制");return;}
            bool autoEnter=db.AutoEnter&&!Terminal(appName);
            for(int i=0;i<16&&ModifiersDown();i++)await Task.Delay(25);
            Func<bool> windowAlive=()=>!closing&&Visible&&text==preview.Text&&
                                       GetForegroundWindow()!=Handle&&to.IsForeground();
            Func<bool> ready=()=>windowAlive()&&!ModifiersDown();
            if(closing||!Visible)return;
            if(!ready()){Say("焦点或按键已变");return;}

            IntPtr nativeFocus=FocusedNativeEdit(to.Window);
            bool native=nativeFocus!=IntPtr.Zero;
            uint seq=0;
            ClipboardSnapshot snapshot=null;
            if(!native){
                if(pendingRestore!=null&&GetClipboardSequenceNumber()==pendingRestoreSeq){
                    snapshot=pendingRestore;
                }else{
                    snapshot=CaptureClipboard();
                }
                restoreToken++;
                pendingRestore=null;pendingRestoreSeq=0;
                try{
                    Clipboard.SetDataObject(BuildTransientClipboardData(Entry.Lines(text),null),true,5,40);
                }catch(ExternalException){Say("剪贴板忙");return;}
                seq=GetClipboardSequenceNumber();
                await Task.Delay(35);
                if(closing||!Visible)return;
                if(!ready()||seq!=GetClipboardSequenceNumber()){
                    RestoreClipboardIfUnchanged(snapshot,seq);
                    Say("焦点或按键已变");return;
                }
            }
            // During SendChord we intentionally hold synthetic Ctrl/Shift, so do not check ModifiersDown inside pasteSafe.
            Func<bool> pasteSafe=()=>windowAlive()&&seq==GetClipboardSequenceNumber();
            var result=await WriteThenEnter(autoEnter,
                ()=>native?Task.FromResult(ready()&&InsertNative(nativeFocus,text)):SendPaste(PasteModeFor(appName),pasteSafe),
                ()=>db.AutoEnter?SendEnter(ready):Task.FromResult(false));
            if(result==SendResult.Failed){
                if(!closing&&Visible)Say(!native&&seq==GetClipboardSequenceNumber()?"请手动粘贴":"写入失败，请复制");
                return;
            }
            if(!native)ScheduleClipboardRestore(snapshot,seq);
            if(closing||!Visible)return;
            RecordUse(null);
            if(result==SendResult.Stopped){Say("未按回车");return;}
            Say(result==SendResult.Entered?"已按回车":"已写入");
            if(db.AfterCopy&&!db.Pin)Collapse();
        }catch(Exception){
            if(!closing&&!IsDisposed)Say("操作未完成");
        }finally{sending=false;}
    }
}
}
