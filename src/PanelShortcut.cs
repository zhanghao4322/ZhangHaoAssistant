using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A tap is a complete, short Ctrl press. Any other key cancels the sequence.
// Keep only Ctrl state and timestamps, never the user's input.
sealed class CtrlTaps
{
    const uint MaxHoldMs=250, MaxIntervalMs=400;
    int pressed;
    uint started,released;
    bool waiting;

    public void Reset(){pressed=0;waiting=false;}
    public bool Update(int side,bool up,uint now)
    {
        if(side==0){Reset();return false;}
        if(!up){
            if(pressed!=0){
                if(pressed!=side)Reset();
                return false;
            }
            pressed=side;started=now;
            return false;
        }
        if(pressed!=side||unchecked(now-started)>MaxHoldMs){Reset();return false;}
        pressed=0;
        if(waiting&&unchecked(now-released)<=MaxIntervalMs){
            Reset();return true;
        }
        released=now;waiting=true;
        return false;
    }
}

// Use one message-only window so hiding, resizing or restyling the panel does
// not invalidate the shortcut. Ordinary combinations use Windows hotkeys.
sealed class PanelShortcut : NativeWindow, IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Device {
        public ushort Page,Usage;
        public uint Flags;
        public IntPtr Target;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct KeyPacket {
        public uint Type,Size;
        public IntPtr Device,Param;
        public ushort Scan,Flags,Reserved,VKey;
        public uint Message,Extra;
    }
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool RegisterRawInputDevices(ref Device device,uint count,uint size);
    [DllImport("user32.dll")]
    static extern uint GetRawInputData(IntPtr input,uint command,out KeyPacket packet,ref uint size,uint header);
    [DllImport("user32.dll")]
    static extern int GetMessageTime();
    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool RegisterHotKey(IntPtr target,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr target,int id);

    readonly CtrlTaps taps=new CtrlTaps();
    readonly Action toggle;
    int id;
    public Keys Current {get;private set;}
    public bool Active {get;private set;}
    public PanelShortcut(Action trigger)
    {
        toggle=trigger;
        CreateHandle(new CreateParams{Parent=new IntPtr(-3),Caption="张浩电脑助手快捷键"});
    }
    public static bool Modifier(Keys key)
    {
        switch(key){
            case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey:
            case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey:
            case Keys.Menu: case Keys.LMenu: case Keys.RMenu: case Keys.LWin: case Keys.RWin:
                return true;
        }
        return false;
    }
    public static string Validate(Keys combo)
    {
        if(combo==Keys.None)return null;
        var key=combo&Keys.KeyCode;
        if(key==Keys.None||Modifier(key)||(int)key>254||!Enum.IsDefined(typeof(Keys),key))
            return "请按下修饰键和一个普通按键。";
        if(key==Keys.F12||key==Keys.Escape||key==Keys.Tab||key==Keys.PrintScreen||
            combo==(Keys.Alt|Keys.F4)||combo==(Keys.Control|Keys.Alt|Keys.Delete))
            return "这是系统保留按键，请换一个组合。";
        if((combo&(Keys.Control|Keys.Shift|Keys.Alt))==0)
            return "请按住 Ctrl、Alt 或 Shift，再按另一个键。";
        return null;
    }
    public static string Display(Keys combo)
    {
        if(combo==Keys.None)return "双击 Ctrl";
        Keys key=combo&Keys.KeyCode;
        string label=key.ToString();
        if(key>=Keys.D0&&key<=Keys.D9)label=((int)key-(int)Keys.D0).ToString();
        switch(key){
            case Keys.Space: label="空格";break;
            case Keys.Return: label="回车";break;
            case Keys.Back: label="退格";break;
            case Keys.Oemcomma: label=",";break;
            case Keys.OemPeriod: label=".";break;
            case Keys.OemMinus: label="-";break;
            case Keys.Oemplus: label="=";break;
            case Keys.OemQuestion: label="/";break;
            case Keys.OemSemicolon: label=";";break;
            case Keys.OemOpenBrackets: label="[";break;
            case Keys.OemCloseBrackets: label="]";break;
            case Keys.OemPipe: label="\\";break;
            case Keys.OemQuotes: label="'";break;
            case Keys.Oemtilde: label="~";break;
        }
        return ((combo&Keys.Control)!=0?"Ctrl + ":"")+((combo&Keys.Alt)!=0?"Alt + ":"")
            +((combo&Keys.Shift)!=0?"Shift + ":"")+label;
    }
    bool WatchCtrl(bool enable)
    {
        // INPUTSINK receives Ctrl transitions while hidden. Do not suppress
        // legacy keyboard messages or change how other programs handle Ctrl.
        var device=new Device{Page=1,Usage=6,Flags=enable?0x100u:1u,Target=enable?Handle:IntPtr.Zero};
        return RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf(typeof(Device)));
    }

    public string Apply(Keys combo)
    {
        if(Active&&combo==Current)return null;
        var error=Validate(combo);
        if(error!=null)return error;
        int next=id==1?2:1;
        if(combo==Keys.None){
            if(!WatchCtrl(true))return "双击 Ctrl 暂不可用，请改用组合键。";
        }else{
            uint mods=0x4000; // MOD_NOREPEAT
            if((combo&Keys.Alt)!=0)mods|=1;
            if((combo&Keys.Control)!=0)mods|=2;
            if((combo&Keys.Shift)!=0)mods|=4;
            if(!RegisterHotKey(Handle,next,mods,(uint)(combo&Keys.KeyCode)))
                return "这个组合已被占用或不可用，请重新录制。";
        }
        // Only release the old binding after the replacement succeeded.
        if(Active){
            if(Current==Keys.None)WatchCtrl(false);
            else UnregisterHotKey(Handle,id);
        }
        taps.Reset();
        Current=combo;Active=true;id=next;
        return null;
    }
    public void CancelTap(){taps.Reset();}
    static bool Pressed(Keys key){return GetAsyncKeyState((int)key)<0;}
    void CtrlEvent(IntPtr input)
    {
        uint header=(uint)(8+IntPtr.Size*2),size=header+16;
        KeyPacket key;
        if(GetRawInputData(input,0x10000003,out key,ref size,header)!=header+16||key.Type!=1){
            taps.Reset();return;
        }
        if(key.VKey!=(int)Keys.ControlKey&&key.VKey!=(int)Keys.LControlKey&&key.VKey!=(int)Keys.RControlKey){
            taps.Reset();return;
        }
        if(Pressed(Keys.ShiftKey)||Pressed(Keys.Menu)||Pressed(Keys.LWin)||Pressed(Keys.RWin)||
           Control.MouseButtons!=MouseButtons.None){taps.Reset();return;}
        int side=((key.Flags&2)!=0||key.VKey==(int)Keys.RControlKey)?2:1;
        if(taps.Update(side,(key.Flags&1)!=0,unchecked((uint)GetMessageTime())))toggle();
    }
    protected override void WndProc(ref Message m)
    {
        if(Active){
            if(m.Msg==0xFF&&Current==Keys.None)CtrlEvent(m.LParam);
            if(m.Msg==0x312&&Current!=Keys.None&&m.WParam.ToInt32()==id){
                toggle();return;
            }
        }
        base.WndProc(ref m);
    }
    public void Dispose()
    {
        if(Active){
            Active=false;
            if(Current==Keys.None)WatchCtrl(false);else UnregisterHotKey(Handle,id);
        }
        if(Handle!=IntPtr.Zero)DestroyHandle();
    }
}

partial class Launch
{
    PanelShortcut shortcut;
    Action<Keys> capture;
    Action<string> showShortcut;
    internal string StartShortcut(Action<string> update)
    {
        showShortcut=update;
        shortcut=new PanelShortcut(ToggleShortcut);
        int stored;
        var preferred=Int32.TryParse((string)root.Attribute("panelHotkey"),out stored)?(Keys)stored:Keys.None;
        string error=shortcut.Apply(preferred);
        if(error!=null){
            var alternate=preferred==Keys.None?Keys.Control|Keys.Alt|Keys.Space:Keys.None;
            if(shortcut.Apply(alternate)==null)error="已临时改用"+PanelShortcut.Display(alternate)+"，可在设置中重新录制。";
            else error="快捷键暂不可用，请通过托盘图标打开设置。";
        }
        UpdateShortcutLabel();
        return error;
    }
    void UpdateShortcutLabel()
    {
        if(showShortcut!=null)showShortcut(shortcut.Active?PanelShortcut.Display(shortcut.Current):"未启用");
    }
    internal void StopShortcut()
    {
        if(shortcut!=null){shortcut.Dispose();shortcut=null;}
    }
    void ToggleShortcut()
    {
        if(IsDisposed||Disposing||shortcut==null)return;
        if(capture!=null){capture(shortcut.Current);return;}
        if(!Enabled||dragging||sizing||moving!=null||menus||grid.ContextMenuStrip.Visible||
            groups.ContextMenuStrip.Visible||folderTab.ContextMenuStrip.Visible)return;
        if(Visible)Hide();
        else{OpenPanel();if(!query.Visible)grid.Focus();}
    }
}
