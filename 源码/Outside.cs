using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Leitschm {
public partial class Window {
    // Request only mouse input while the visible panel needs outside clicks.
    [StructLayout(LayoutKind.Sequential)]
    struct Device {public ushort page,usage; public uint flags;public IntPtr target;}
    [StructLayout(LayoutKind.Sequential)]
    struct Header {public uint type,size; public IntPtr device,param;}
    [StructLayout(LayoutKind.Sequential)]
    struct MousePacket {public Header header;public uint options,buttons,raw;public int x,y;public uint extra;}
    [DllImport("user32.dll")]static extern bool RegisterRawInputDevices(ref Device d,uint count,uint size);
    [DllImport("user32.dll")]static extern uint GetRawInputData(IntPtr id,uint cmd,out MousePacket data,ref uint size,uint header);
    [DllImport("user32.dll")]static extern uint GetMessagePos();
    [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("kernel32.dll")]static extern uint GetCurrentProcessId();
    const uint RIDEV_REMOVE=0x00000001,RIDEV_INPUTSINK=0x00000100,RID_INPUT=0x10000003,RIM_TYPEMOUSE=0,RI_MOUSE_BUTTON_DOWN=0x0155;
    static readonly uint headerSize=(uint)Marshal.SizeOf(typeof(Header)),packetSize=(uint)Marshal.SizeOf(typeof(MousePacket));
    bool listening;
    Timer fallback=new Timer{Interval=25};
    int held;
    static int MouseKeys(){return (GetAsyncKeyState(1)<0?1:0)|(GetAsyncKeyState(2)<0?2:0)|(GetAsyncKeyState(4)<0?4:0);}
    void Watch(){
        bool enable=db.Hover&&Visible&&!closing;
        fallback.Stop();
        if(listening==enable)return;
        Device d=new Device{page=1,usage=2,flags=enable?RIDEV_INPUTSINK:RIDEV_REMOVE,target=enable?Handle:IntPtr.Zero};
        if(RegisterRawInputDevices(ref d,1,(uint)Marshal.SizeOf(typeof(Device))))listening=enable;
        else if(enable){held=MouseKeys();fallback.Start();}
    }
    void Poll(object sender,EventArgs e){
        int state=MouseKeys();if((state&~held)!=0)CheckPoint(Cursor.Position);held=state;
    }
    void ReadMouse(IntPtr h){
        MousePacket data;uint size=packetSize;
        if(GetRawInputData(h,RID_INPUT,out data,ref size,headerSize)!=packetSize||data.header.type!=RIM_TYPEMOUSE)return;
        if(!IsPress(data.buttons))return;
        uint pos=GetMessagePos();CheckPoint(new Point((short)pos,(short)(pos>>16)));
    }
    static bool IsPress(uint buttons){return (buttons&RI_MOUSE_BUTTON_DOWN)!=0;}
    void CheckPoint(Point p){
        uint owner;IntPtr h=WindowFromPoint(p);GetWindowThreadProcessId(h,out owner);
        OutsidePress(owner==GetCurrentProcessId()||(h==IntPtr.Zero&&Bounds.Contains(p)));
    }
    void OutsidePress(bool inside){
        if(!inside&&Visible&&db.Hover&&!closing&&!suspended)Collapse();
    }
    CheckBox HoverSwitch(){
        var b=Put(new CheckBox{AccessibleName="悬停展开 · 外点收起",Appearance=Appearance.Button,Checked=db.Hover,
            TextAlign=ContentAlignment.MiddleCenter,BackColor=Silver,AutoSize=false,TabStop=false},325,6,19,17);
        b.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        b.Paint+=OnHoverPaint;
        tips.SetToolTip(b,b.AccessibleName);StyleHover(b);
        b.CheckedChanged+=OnHoverCheckedChanged;
        return b;
    }
    static void StyleHover(CheckBox b){b.ForeColor=b.Checked?Navy:Color.Black;b.BackColor=b.Checked?Color.WhiteSmoke:Silver;}
    static void OnHoverPaint(object o,PaintEventArgs e){var b=(CheckBox)o;Glyph.Draw(e.Graphics,b.ClientRectangle,false,b.Checked,false);}
    void OnHoverCheckedChanged(object o,EventArgs e){
        var b=(CheckBox)o;StyleHover(b);db.Hover=b.Checked;
        if(rail!=null)rail.ByHover=b.Checked;
        if(tray!=null)Watch();
        ScheduleSave();
    }
}
}
