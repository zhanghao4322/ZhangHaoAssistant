using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
partial class Launch{
static readonly Font Body=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
static readonly Font Small=new Font("Microsoft YaHei UI",13,FontStyle.Regular,GraphicsUnit.Pixel);
static readonly Font Heading=new Font("Microsoft YaHei UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
static readonly Font Weight=new Font("Microsoft YaHei UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
static readonly Font Symbols=new Font("Segoe MDL2 Assets",14,FontStyle.Regular,GraphicsUnit.Pixel);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint PrivateExtractIcons(string file,int index,int cx,int cy,out IntPtr hIcon,out uint resource,uint count,uint flags);
static Bitmap portrait;
static Bitmap Portrait(){
if(portrait==null){
IntPtr h;uint id;
if(PrivateExtractIcons(Application.ExecutablePath,0,256,256,out h,out id,1,0)==1&&h!=IntPtr.Zero){
try{portrait=Icon.FromHandle(h).ToBitmap();}finally{DestroyIcon(h);}}
else portrait=Icon.ExtractAssociatedIcon(Application.ExecutablePath).ToBitmap();}
return portrait;}
class Brand:Control{
public Brand(string caption){
SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor,true);
BackColor=Color.Transparent;Font=Heading;Text=caption;TabStop=false;AccessibleName=caption;}
protected override void OnPaint(PaintEventArgs e){
var g=e.Graphics;int d=28,top=(Height-d)/2;
var image=Portrait();float zoom=d/(image.Width*.48f);
g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
using(var brush=new TextureBrush(image,WrapMode.Clamp)){
brush.TranslateTransform(d*.50f-image.Width*.496f*zoom,top+d*.5f-image.Height*.335f*zoom);
brush.ScaleTransform(zoom,zoom);g.FillEllipse(brush,1,top,d-1,d-1);}
using(var line=new Pen(Color.FromArgb(55,ForeColor)))g.DrawEllipse(line,1,top,d-1,d-1);
TextRenderer.DrawText(g,Text,Font,new Rectangle(37,0,Width-37,Height),ForeColor,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
}}
class Sheet:Form{
public Func<Keys,bool> CommandKey;
protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
if(CommandKey!=null&&CommandKey(keyData))return true;
return base.ProcessCmdKey(ref msg,keyData);}
Launch app;
Button close;
Brand header;
public Sheet(Launch a,string caption,int w,int h){
app=a;Font=Body;Text=a.Text+" · "+caption;
FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;ClientSize=new Size(w,h);
header=new Brand(Text){Bounds=new Rectangle(18,5,w-76,44)};
close=new Button{Text="\uE8BB",AccessibleName="关闭",Font=Symbols,Bounds=new Rectangle(w-49,10,34,34),TabStop=false,DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat};
close.FlatAppearance.BorderSize=0;Controls.Add(header);Controls.Add(close);
Point grab=Point.Empty;
header.MouseDown+=(o,e)=>{if(e.Button==MouseButtons.Left)grab=e.Location;};
header.MouseMove+=(o,e)=>{if(e.Button==MouseButtons.Left)Location=new Point(Left+e.X-grab.X,Top+e.Y-grab.Y);};
Apply();}
public void Apply(){
BackColor=app.bg;ForeColor=app.ink;header.ForeColor=app.ink;
close.BackColor=app.bg;close.ForeColor=app.muted;close.FlatAppearance.MouseOverBackColor=app.surface;
Invalidate(true);}
protected override void OnPaint(PaintEventArgs e){
using(var pen=new Pen(app.surface)){e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);e.Graphics.DrawLine(pen,20,54,Width-20,54);}
base.OnPaint(e);}
}
static Button ActionButton(string text,DialogResult result,int x,int y,int w){
var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,Bounds=new Rectangle(x,y,w,35),DialogResult=result};b.FlatAppearance.BorderSize=0;return b;}
string ask(string title,string value){
using(var f=new Sheet(this,title,354,175)){
var field=new Panel{Bounds=new Rectangle(20,72,314,36),BackColor=surface};
var input=new TextBox{BackColor=surface,ForeColor=ink,Text=value,Left=10,Top=7,Width=294,BorderStyle=BorderStyle.None};
field.Controls.Add(input);var ok=ActionButton("确定",DialogResult.OK,247,122,87);var cancel=ActionButton("取消",DialogResult.Cancel,153,122,84);
ok.BackColor=mint;ok.ForeColor=bg;cancel.BackColor=surface;cancel.ForeColor=ink;
f.Controls.AddRange(new Control[]{field,cancel,ok});f.AcceptButton=ok;f.CancelButton=cancel;
f.Shown+=delegate{input.Focus();input.SelectAll();};
return f.ShowDialog(this)==DialogResult.OK?input.Text.Trim():"";}}
Brand brand;
Button newGroup,statsButton,cleanButton;
Button[] topButtons;
bool sizing,ready;
int baseHeight=398,lastW,lastH,lastBase;
int RowSize{get{return Width<620?55:41;}}
int StatsHeight{get{return showStats?10+RowSize*((stats.Count+1)/2):0;}}
int GroupLimit{get{return Math.Max(1,(Height-StatsHeight-178)/37-1);}}
void InitSizing(){
var area=Screen.PrimaryScreen.WorkingArea;
baseHeight=Math.Max(254,Math.Min(area.Height,(int?)root.Attribute("panelHeight")??398));
Width=Math.Max(430,Math.Min(area.Width,(int?)root.Attribute("panelWidth")??660));
ready=true;ResizeStats();}
void Reflow(){
if(!ready)return;
int bottom=Height-StatsHeight;
if(lastW==Width&&lastH==Height&&lastBase==bottom)return;
lastW=Width;lastH=Height;lastBase=bottom;
SuspendLayout();
for(int i=0;i<3;i++)topButtons[i].SetBounds(Width-118+i*37,7,34,34);
int q=Math.Min(166,Width-316);query.SetBounds(Width-128-q,14,q,24);
brand.SetBounds(13,5,query.Left-21,38);
newGroup.SetBounds(8,bottom-122,105,34);cleanButton.SetBounds(8,bottom-85,105,34);statsButton.SetBounds(8,bottom-48,105,34);
groups.SetBounds(8,52,105,groups.Height);LayoutGroups();
grid.SetBounds(122,53,Width-131,Math.Max(76,bottom-66));
ResumeLayout(false);
gradient();}
public void ResizeStats(){
if(!ready||sizing)return;
var work=Screen.PrimaryScreen.WorkingArea;
MinimumSize=new Size(430,Math.Min(work.Height,254+StatsHeight));MaximumSize=work.Size;
Height=Math.Min(work.Height,baseHeight+StatsHeight);Reflow();LayoutDock();Invalidate();}
protected override void OnSizeChanged(EventArgs e){
base.OnSizeChanged(e);if(ready&&sizing){MinimumSize=new Size(430,Math.Min(Screen.PrimaryScreen.WorkingArea.Height,254+StatsHeight));Reflow();}}
protected override void WndProc(ref Message m){
if(ready&&m.Msg==0x84){
int lp=unchecked((int)m.LParam.ToInt64());var p=PointToClient(new Point((short)lp,(short)(lp>>16)));
bool l=p.X<6,r=p.X>=Width-6,t=p.Y<6,b=p.Y>=Height-6;
if(l||r||t||b){m.Result=(IntPtr)(t?(l?13:r?14:12):b?(l?16:r?17:15):l?10:11);return;}}
if(ready&&m.Msg==0x231)sizing=true;
base.WndProc(ref m);
if(ready&&m.Msg==0x232&&sizing){
sizing=false;baseHeight=Math.Max(254,Height-StatsHeight);
root.SetAttributeValue("panelWidth",Width);root.SetAttributeValue("panelHeight",baseHeight);
root.SetAttributeValue("x",Left);root.SetAttributeValue("y",Top);save();ResizeStats();}}
protected override void OnPaint(PaintEventArgs e){
base.OnPaint(e);var g=e.Graphics;int bottom=Height-StatsHeight;
using(var p=new Pen(sizing?mint:surface)){g.DrawRectangle(p,0,0,Width-1,Height-1);if(showStats)g.DrawLine(p,17,bottom-6,Width-17,bottom-6);}
if(!showStats)return;
int step=(Width-16)/2,span=step-18;
for(int i=0;i<stats.Count;i++){
var a=stats[i].Split('|');int x=17+(i==4&&stats.Count==5?1:i%2)*step,y=bottom+2+i/2*RowSize;
bool narrow=Width<620;
var flags=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter;
TextRenderer.DrawText(g,a[0],Small,new Rectangle(x,y,81,22),muted,flags);
TextRenderer.DrawText(g,a[1],narrow?Small:Body,narrow?new Rectangle(x,y+19,span,21):new Rectangle(x+76,y,span-76,22),ink,flags|(narrow?TextFormatFlags.Left:TextFormatFlags.Right));
double v=double.Parse(a[2]);int line=y+(narrow?43:27);
if(v>=0){using(var track=new SolidBrush(surface))g.FillRectangle(track,x,line,span,3);using(var fill=new SolidBrush(v>=90?warning:mint))g.FillRectangle(fill,x,line,(int)(span*.01*Math.Min(100,v)),3);}}}
}




