using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;

using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Globalization;
partial class PanelMeter:Form{
[DllImport("kernel32.dll")]static extern bool GetSystemTimes(out ulong i,out ulong k,out ulong u);
[DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx([In,Out]ulong[] a);
[DllImport("user32.dll")]static extern bool SetProcessDPIAware();
ulong idle,total; 
List<string> rows=new List<string>();List<string> gpu=new List<string>();
bool compact,busy,drag;Point grab;
Font normal=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel),bold=new Font("Microsoft YaHei UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
Color mint=Color.FromArgb(94,230,191),gray=Color.FromArgb(155,176,199);
string item(string name,double v,string info){return name+"|"+info+"|"+v;}
double num(string s){double d;return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out d)?d:-1;}
void graphics(){
if(busy)return;busy=true;
System.Threading.ThreadPool.QueueUserWorkItem(delegate{
var list=new List<string>();var heat=new List<Reading>();
try{
var path=Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe");
if(!File.Exists(path)&&Environment.Is64BitOperatingSystem&&!Environment.Is64BitProcess)path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Sysnative","nvidia-smi.exe");
if(!File.Exists(path))path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"NVIDIA Corporation","NVSMI","nvidia-smi.exe");
if(File.Exists(path))using(var p=Process.Start(new ProcessStartInfo(path,"--query-gpu=name,utilization.gpu,memory.used,memory.total,temperature.gpu,power.draw --format=csv,noheader,nounits"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})){
if(!p.WaitForExit(4000)){p.Kill();throw new Exception();}

foreach(string line in p.StandardOutput.ReadToEnd().Split('\n')){
var a=line.Split(',');if(a.Length!=6)continue;
if(a[0].IndexOf("NPU",StringComparison.OrdinalIgnoreCase)>=0)continue;double v=num(a[1]),m=num(a[2]),cap=num(a[3]),temp=num(a[4]),w=num(a[5]);
string id="显卡";
heat.Add(new Reading("nv/"+heat.Count+"/"+a[0],"显卡",a[0].Trim(),"NVIDIA",temp));
list.Add(item(id,v,(v>=0?v+"%":"—")+(temp>=0?"   "+temp+"℃":"")+(w>0?"   "+w.ToString("0.0")+" W":"")));
if(cap>0&&m>=0)list.Add(item("显存",100*m/cap,string.Format("{0:0.0} / {1:0.#} GB",m/1024,cap/1024)));break;
}
}
}catch{}
try{BeginInvoke((Action)delegate{gpu=list;busy=false;nvidia=heat;Record(heat);Combine();});}catch{}
});
}
void sample(){
rows.Clear();ulong i,k,u;
if(GetSystemTimes(out i,out k,out u)){
ulong t=k+u;double v=total>0&&t>total?100-100.0*(i-idle)/(t-total):-1;
rows.Add(item("处理器",v,v<0?"采样中":v.ToString("0")+"%"));idle=i;total=t;}else rows.Add(item("处理器",-1,"—"));
ulong[] mem=new ulong[8];mem[0]=64;
if(GlobalMemoryStatusEx(mem)&&mem[1]>0){
double cap=mem[1]/1073741824.0,m=cap-mem[2]/1073741824.0;
rows.Add(item("内存",100*m/cap,string.Format("{0:0.0} / {1:0.#} GB    {2:0}%",m,cap,100*m/cap)));}
else rows.Add(item("内存",-1,"—"));
AddThermalRows();
launcher.stats=new List<string>(rows);launcher.ResizeStats();Height=48+rows.Count*(compact?29:42)+28;Invalidate();
}

void label(Graphics g,string s,int x,int y,int width,Color c,bool right,bool strong){
TextRenderer.DrawText(g,s,strong?bold:normal,new Rectangle(x,y,width,24),c,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|(right?TextFormatFlags.Right:TextFormatFlags.Left));}
protected override void OnPaint(PaintEventArgs e){
Graphics g=e.Graphics;launcher.PaintWash(g,ClientRectangle);
using(var b=new SolidBrush(mint))g.FillEllipse(b,17,18,9,9);
label(g,"硬件监控",33,10,93,launcher.ink,false,true);
label(g,TopMost?"已置顶":"置顶",130,10,62,TopMost?mint:gray,false,false);
label(g,compact?"展开":"精简",196,10,48,gray,false,false);
label(g,"—",251,10,30,gray,false,true);label(g,"×",289,10,28,gray,false,true);
int y=46;
foreach(var row in rows){
var a=row.Split('|');double v=double.Parse(a[2]);Color c=v>=90?launcher.warning:mint;
label(g,a[0],14,y,92,gray,false,false);label(g,a[1],105,y,198,launcher.ink,true,false);
if(!compact&&v>=0){using(var b=new SolidBrush(launcher.surface))g.FillRectangle(b,17,y+28,284,4);
using(var b=new SolidBrush(c))g.FillRectangle(b,17,y+28,(int)(2.84*Math.Min(v,100)),4);}
y+=compact?29:42;}
label(g,"▦   启动台",14,y,180,mint,false,false);label(g,DateTime.Now.ToString("HH:mm:ss"),198,y,105,gray,true,false);
}
protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.ExStyle|=0x80;return cp;}}
Launch launcher;
[DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
protected override void WndProc(ref Message m){if(m.Msg==786){if(launcher.Visible)launcher.Hide();else launcher.OpenPanel();return;}base.WndProc(ref m);}
PanelMeter(System.Threading.EventWaitHandle wake){
launcher=new Launch();launcher.scan=delegate{ScanHeat(true);graphics();};Icon=launcher.Icon;
ShowInTaskbar=false;
Text="硬件监控";FormBorderStyle=FormBorderStyle.None;Width=318;DoubleBuffered=true;TopMost=true;launcher.changed=delegate{BackColor=launcher.BackColor;mint=launcher.accent;gray=launcher.muted;Invalidate();};launcher.changed();Opacity=.96;
StartPosition=FormStartPosition.Manual;var area=Screen.PrimaryScreen.WorkingArea;Location=new Point(area.Right-338,area.Top+24);
var menu=launcher.ThemeMenu();menu.Items.Add("温度统计",null,delegate{launcher.Temperatures();});menu.Items.Add("切换置顶",null,delegate{TopMost=!TopMost;Invalidate();});
menu.Items.Add("切换精简模式",null,delegate{compact=!compact;sample();});
foreach(int val in new[]{100,85,70,50}){int op=val;menu.Items.Add("透明度（不透明 "+op+"%）",null,delegate{Opacity=op/100.0;});}
ContextMenuStrip=menu;
MouseDown+=(o,e)=>{if(e.Button!=MouseButtons.Left)return;
if(e.Y>=Height-30){launcher.OpenPanel();return;}
if(e.Y<42&&e.X>=130){if(e.X>=246)Hide();else if(e.X>=193){compact=!compact;sample();}else{TopMost=!TopMost;Invalidate();}return;}
drag=true;grab=e.Location;};
MouseMove+=(o,e)=>{if(drag&&e.Button==MouseButtons.Left)Location=new Point(Left+e.X-grab.X,Top+e.Y-grab.Y);};MouseUp+=delegate{drag=false;};
var timer=new Timer{Interval=1000};int tick=0;timer.Tick+=delegate{sample();if(++tick%2==0)graphics();if(tick%5==0)ScanHeat(false);};
bool allowExit=false;var trayMenu=launcher.ThemeMenu();
var tray=new NotifyIcon{Text="张浩电脑助手 · 单击打开",Icon=launcher.Icon,ContextMenuStrip=trayMenu,Visible=true};
Action toggle=delegate{if(Visible)Hide();else{Show();Activate();}};
tray.MouseClick+=(o,e)=>{if(e.Button==MouseButtons.Left)launcher.OpenPanel();};
var entry=new ToolStripMenuItem("隐藏悬浮窗",null,delegate{toggle();});trayMenu.Items.Add("打开启动台",null,delegate{launcher.OpenPanel();});trayMenu.Items.Add(entry);
launcher.cleanupTray=trayMenu.Items.Add("垃圾清理",null,delegate{launcher.Cleanup();});trayMenu.Items.Add("温度统计",null,delegate{launcher.Temperatures();});trayMenu.Items.Add("设置",null,delegate{launcher.Settings();});
var dock=new ToolStripMenuItem("停靠位置");foreach(string side in new[]{"左上","上","右上","左","自由","右","左下","下","右下"})dock.DropDownItems.Add(side=="自由"?"居中自由摆放":side+"停靠",null,delegate{launcher.DockAt(side);});trayMenu.Items.Add(dock);
trayMenu.Opened+=delegate{launcher.menus=true;};trayMenu.Closed+=delegate{launcher.menus=false;};
var auto=new ToolStripMenuItem("开机自启");trayMenu.Items.Add(auto);
string runKey=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
auto.Checked=Microsoft.Win32.Registry.GetValue(runKey,"ZhangHaoAssistant",null)!=null;
var args=Environment.GetCommandLineArgs();
string startupPath=args.Length==3 && args[1]=="--launcher" && Path.IsPathRooted(args[2]) && File.Exists(args[2]) ? args[2] : Application.ExecutablePath;
auto.Click+=delegate{using(var k=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){if(auto.Checked)k.DeleteValue("ZhangHaoAssistant",false);else k.SetValue("ZhangHaoAssistant","\""+startupPath+"\"");auto.Checked=!auto.Checked;}};
trayMenu.Items.Add("退出",null,delegate{allowExit=true;Close();});
menu.Items.Add("隐藏悬浮窗",null,delegate{Hide();});
FormClosing+=(o,e)=>{if(!allowExit && (e.CloseReason==CloseReason.UserClosing||e.CloseReason==CloseReason.TaskManagerClosing)){e.Cancel=true;Hide();}};
trayMenu.Opening+=delegate{entry.Text=Visible?"隐藏悬浮窗":"单独显示硬件监控";};

Opacity=0;var edge=new Timer{Interval=15};edge.Tick+=delegate{if(wake.WaitOne(0))launcher.OpenPanel();else launcher.Edge(Cursor.Position);};
FormClosed+=delegate{timer.Stop();edge.Stop();tray.Visible=false;tray.Dispose();};
Shown+=delegate{BeginInvoke((Action)delegate{Hide();Opacity=.96;launcher.StartDock();edge.Start();});if(RegisterHotKey(Handle,1,0x4003,32))trayMenu.Items[0].Text="启动台    Ctrl+Alt+空格";sample();graphics();ScanHeat(true);timer.Start();};
}
[STAThread]static void Main(){
bool first;
using(var wake=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\ZhangHaoAssistant.Wake",out first)){
if(!first){wake.Set();return;}
SetProcessDPIAware();Application.EnableVisualStyles();
Application.Run(new PanelMeter(wake));
}}
}
