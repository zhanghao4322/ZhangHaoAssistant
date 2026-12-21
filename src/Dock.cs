using System;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using Microsoft.Win32;
partial class Launch:Form{
TextBox query=new TextBox();
ListBox groups=new ListBox();
ListView grid=new ListView();
ImageList icons=new ImageList();
const string settings=@"HKEY_CURRENT_USER\Software\ZhangHaoAssistant";
XElement root;
public Color bg=Color.FromArgb(19,29,42),surface=Color.FromArgb(32,47,65),mint=Color.FromArgb(94,230,191);
XElement current{get{return groups.SelectedItem as XElement;}}
[StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Info{public IntPtr h;public int index;public uint flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string type;}
[DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SHGetFileInfo(string path,uint attr,out Info info,uint size,uint flags);
[DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
void save(){try{Registry.SetValue(settings,"Layout",root.ToString(SaveOptions.DisableFormatting));}catch(Exception ex){MessageBox.Show("保存失败 "+ex.Message);}}
void refresh(){
grid.BeginUpdate();grid.Items.Clear();icons.Images.Clear();
string key=query.Text.Trim();
foreach(var group in root.Elements()){
if(key==""&&group!=current)continue;
foreach(var x in group.Elements()){
string name=(string)x.Attribute("name"),path=x.Value;
if(name.IndexOf(key,StringComparison.OrdinalIgnoreCase)<0)continue;
icons.Images.Add(shellImage(appId(path)?appsPrefix+path:path));var item=grid.Items.Add(name,icons.Images.Count-1);item.Tag=x;item.ToolTipText=(string)group.Attribute("name")+" · "+path;
}}
grid.EndUpdate();}
void add(string[] paths){
if(current==null)return;
foreach(string path in paths){
bool exists=false;foreach(var x in current.Elements())if(string.Equals(x.Value,path,StringComparison.OrdinalIgnoreCase))exists=true;
if(!exists)current.Add(new XElement("item",new XAttribute("name",displayName(path)),path));}
save();query.Clear();refresh();}
void runItem(){
var item=grid.SelectedItems.Count>0?grid.SelectedItems[0]:grid.Items.Count>0?grid.Items[0]:null;if(item==null)return;
string p=((XElement)item.Tag).Value;
try{if(appId(p)){if(appName(p)==null)throw new Exception("应用未安装");Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),appsPrefix+p);}else Process.Start(new ProcessStartInfo(p){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(p)??""});Hide();}catch(Exception ex){MessageBox.Show("无法打开 "+p+"\n"+ex.Message);}}
[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
Button button(string title,int left,int top,int width,Action fn){
var b=new Button{Text=title,Left=left,Top=top,Width=width,Height=34,BackColor=surface,ForeColor=mint,FlatStyle=FlatStyle.Flat};b.FlatAppearance.BorderSize=0;b.Click+=delegate{fn();};Controls.Add(b);return b;}
public List<string> stats=new List<string>();
public bool menus,dragging;
bool manual,armed=true;
int away;
Point origin;
string side{get{return (string)root.Attribute("side")??"右";}}
public void DockAt(string s){root.SetAttributeValue("side",s);root.SetAttributeValue("x",null);root.SetAttributeValue("y",null);save();place();if(s=="自由")OpenPanel();}
public void Snap(){
var r=Screen.PrimaryScreen.WorkingArea;
string x=Left<=r.Left+48?"左":Right>=r.Right-48?"右":"";
string y=Top<=r.Top+48?"上":Bottom>=r.Bottom-48?"下":"";
root.SetAttributeValue("side",x+y==""?"自由":x+y);
root.SetAttributeValue("x",Left);root.SetAttributeValue("y",Top);save();place();}
void place(){
var r=Screen.PrimaryScreen.WorkingArea;
int x=(int?)root.Attribute("x")??r.Left+(r.Width-Width)/2,y=(int?)root.Attribute("y")??r.Top+(r.Height-Height)/2;
Location=new Point(side.Contains("左")?r.Left:side.Contains("右")?r.Right-Width:Math.Max(r.Left,Math.Min(x,r.Right-Width)),side.Contains("上")?r.Top:side.Contains("下")?r.Bottom-Height:Math.Max(r.Top,Math.Min(y,r.Bottom-Height)));}bool showStats;
public void LayoutDock(){if(!dragging&&!sizing)place();}public void StartDock(){place();if(side=="自由")OpenPanel();}public void OpenPanel(){foreach(Form dialog in OwnedForms)if(dialog.Visible&&dialog.Modal){dialog.BringToFront();dialog.Activate();return;}manual=true;away=0;place();Show();BringToFront();Activate();query.Focus();query.SelectAll();}
protected override bool ShowWithoutActivation{get{return !manual;}}
protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=128;return cp;}}
public void Edge(Point p){
var r=Screen.PrimaryScreen.WorkingArea;
if(side=="自由")return;
bool vertical=side.Contains("左")||side.Contains("右"),horizontal=side.Contains("上")||side.Contains("下");
int dx=Math.Abs(p.X-(side.Contains("左")?r.Left:r.Right-1)),dy=Math.Abs(p.Y-(side.Contains("上")?r.Top:r.Bottom-1));
bool hot=vertical&&horizontal?(dx<7&&dy<Height||dy<7&&dx<Width):vertical?dx<7&&p.Y>=Top&&p.Y<Bottom:dy<7&&p.X>=Left&&p.X<Right;if(!hot){armed=true;hover=0;}
if(!Visible){if(hot&&armed&&++hover>=openTicks){armed=false;manual=false;away=0;place();Show();}return;}
if(moving!=null||sizing||dragging||menus||!Enabled||grid.ContextMenuStrip.Visible||groups.ContextMenuStrip.Visible||Bounds.Contains(p)||hot||MouseButtons!=MouseButtons.None){away=0;if(Bounds.Contains(p)||dragging)manual=false;return;}
if(!manual&&++away>=closeTicks){Hide();armed=true;}}
public Launch(){
Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="张浩电脑助手";DoubleBuffered=true;Font=Body;ShowInTaskbar=false;TopMost=true;FormBorderStyle=FormBorderStyle.None;BackColor=bg;ForeColor=ink;ClientSize=new Size(660,426);StartPosition=FormStartPosition.Manual;KeyPreview=true;
string saved=Registry.GetValue(settings,"Layout",null) as string;if(saved!=null)root=XElement.Parse(saved);
if(root==null){root=new XElement("launcher",new XElement("group",new XAttribute("name","常用")),new XElement("group",new XAttribute("name","工作")),new XElement("group",new XAttribute("name","文件夹")));}
migrateApps();var title=brand=new Brand(Text);Controls.Add(title);MouseEventHandler down=(o,e)=>{if(e.Button==MouseButtons.Left){if(o==this&&showStats&&e.Y>=Height-StatsHeight)return;dragging=true;origin=PointToClient(Cursor.Position);}};
MouseEventHandler moveWindow=(o,e)=>{if(dragging)Location=new Point(Cursor.Position.X-origin.X,Cursor.Position.Y-origin.Y);};
MouseEventHandler up=(o,e)=>{if(dragging){dragging=false;Snap();}};
MouseClick+=(o,e)=>{if(e.Button==MouseButtons.Left&&showStats&&e.Y>=Height-StatsHeight)Temperatures();};
title.MouseDown+=down;title.MouseMove+=moveWindow;title.MouseUp+=up;MouseDown+=down;MouseMove+=moveWindow;MouseUp+=up;VisibleChanged+=delegate{if(!Visible){armed=false;query.Clear();query.Hide();}};
query.SetBounds(380,9,166,22);query.BorderStyle=BorderStyle.None;query.Visible=false;query.TextChanged+=delegate{refresh();};Controls.Add(query);
Action search=delegate{query.Visible=true;query.Focus();query.SelectAll();};
query.LostFocus+=delegate{if(query.TextLength==0)query.Hide();};
var tools=ThemeMenu();
tools.Opened+=delegate{menus=true;};tools.Closed+=delegate{menus=false;};
tools.Items.Add("温度统计",null,delegate{Temperatures();});
tools.Items.Add("设置",null,delegate{Settings();});
tools.Items.Add("搜索    Ctrl+F",null,delegate{search();});
tools.Items.Add(new ToolStripSeparator());
tools.Items.Add("添加文件…",null,delegate{using(var d=new OpenFileDialog{Multiselect=true,DereferenceLinks=false})if(d.ShowDialog(this)==DialogResult.OK)add(d.FileNames);});
tools.Items.Add("添加文件夹…",null,delegate{using(var d=new FolderBrowserDialog())if(d.ShowDialog(this)==DialogResult.OK)add(new[]{d.SelectedPath});});
topButtons=new Button[3];topButtons[0]=button("\uE721",550,1,34,search);
topButtons[1]=button("\uE700",586,1,34,delegate{tools.Show(this,new Point(Width-176,42));});
topButtons[2]=button("\uE8BB",622,1,34,Hide);
foreach(Control b in Controls)if(b is Button){b.Font=Symbols;b.TabStop=false;}
groups.SetBounds(6,42,103,265);groups.BorderStyle=BorderStyle.None;groups.IntegralHeight=false;groups.ItemHeight=37;groups.DrawMode=DrawMode.OwnerDrawFixed;
groups.DrawItem+=(o,e)=>{if(e.Index<0)return;bool sel=(e.State&DrawItemState.Selected)!=0;var r=e.Bounds;
using(var back=wash(groups.Top))e.Graphics.FillRectangle(back,r);
bool target=e.Index==dropIndex;if(target||sel){using(var b=new SolidBrush(target?mint:surface))e.Graphics.FillRectangle(b,0,r.Top+2,r.Width,33);
using(var b=new SolidBrush(mint))e.Graphics.FillRectangle(b,1,r.Top+11,3,15);}
r.X+=14;r.Width-=16;
TextRenderer.DrawText(e.Graphics,(string)((XElement)groups.Items[e.Index]).Attribute("name"),sel||target?Weight:Body,r,target?bg:ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);};Controls.Add(groups);foreach(var g in root.Elements())groups.Items.Add(g);
groups.SelectedIndexChanged+=delegate{groups.Invalidate();groups.Height=Math.Max(37,Math.Min(GroupLimit,groups.Items.Count)*37);query.Clear();refresh();};
cleanButton=button("垃圾清理",8,350,105,Cleanup);
newGroup=button("＋ 分组",6,313,103,delegate{string s=ask("新建分组","");if(s=="")return;var g=new XElement("group",new XAttribute("name",s));root.Add(g);groups.Items.Add(g);groups.SelectedItem=g;save();});
var gm=ThemeMenu();gm.Items.Add("重命名分组",null,delegate{string s=ask("分组名称",(string)current.Attribute("name"));if(s!=""){current.SetAttributeValue("name",s);groups.Invalidate();save();}});
gm.Items.Add("删除空分组",null,delegate{if(groups.Items.Count<=1||current.HasElements)return;var g=current;g.Remove();groups.Items.Remove(g);groups.SelectedIndex=0;save();});groups.ContextMenuStrip=gm;
groups.MouseDown+=(o,e)=>{int i=groups.IndexFromPoint(e.Location);if(i>=0&&e.Button==MouseButtons.Right)groups.SelectedIndex=i;};
icons.ColorDepth=ColorDepth.Depth32Bit;icons.ImageSize=new Size(32,32);
grid.BackgroundImageTiled=true;grid.SetBounds(116,44,540,338);grid.Font=Small;grid.HandleCreated+=delegate{SendMessage(grid.Handle,0x1035,IntPtr.Zero,new IntPtr((82<<16)|86));};grid.LargeImageList=icons;grid.BackColor=surface;grid.ForeColor=ink;grid.BorderStyle=BorderStyle.None;grid.MultiSelect=false;grid.ShowItemToolTips=true;grid.Activation=ItemActivation.OneClick;grid.ItemActivate+=delegate{if(!suppressLaunch&&moving==null)runItem();};Controls.Add(grid);
var m=ThemeMenu();
m.Items.Add("选择应用或快捷方式…",null,delegate{using(var d=new OpenFileDialog{Title="选择应用或快捷方式",Filter="应用和快捷方式|*.exe;*.lnk;*.url;*.appref-ms;*.bat;*.cmd|所有文件|*.*",Multiselect=true,DereferenceLinks=false,RestoreDirectory=true})if(d.ShowDialog(this)==DialogResult.OK)add(d.FileNames);});
m.Items.Add(new ToolStripSeparator());m.Items.Add("重命名",null,delegate{var x=(XElement)grid.SelectedItems[0].Tag;string s=ask("图标名称",(string)x.Attribute("name"));if(s!=""){x.SetAttributeValue("name",s);save();refresh();}});
var move=new ToolStripMenuItem("移至分组");m.Items.Add(move);
m.Items.Add("移除图标（保留文件）",null,delegate{((XElement)grid.SelectedItems[0].Tag).Remove();save();refresh();});
m.Opening+=(o,e)=>{for(int i=1;i<m.Items.Count;i++)m.Items[i].Available=grid.SelectedItems.Count>0;if(grid.SelectedItems.Count==0)return;var x=(XElement)grid.SelectedItems[0].Tag;move.DropDownItems.Clear();foreach(var g in root.Elements())if(CanMove(x,g))move.DropDownItems.Add((string)g.Attribute("name"),null,delegate{Transfer(x,g);});};grid.ContextMenuStrip=m;
EnableMoves();
KeyPress+=(o,e)=>{if(!query.Focused&&!char.IsControl(e.KeyChar)){search();query.SelectedText=e.KeyChar.ToString();e.Handled=true;}};
KeyDown+=(o,e)=>{if(e.Control&&e.KeyCode==Keys.F){e.SuppressKeyPress=true;search();return;}if(e.KeyCode==Keys.Escape){if(query.Visible){query.Clear();query.Hide();}else Hide();}if(e.KeyCode==Keys.Enter&&!(ActiveControl is Button)){e.SuppressKeyPress=true;runItem();}};
FormClosing+=(o,e)=>{if(e.CloseReason==CloseReason.UserClosing||e.CloseReason==CloseReason.TaskManagerClosing){e.Cancel=true;Hide();}};
groups.SelectedIndex=0;
if(saved==null){add(new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Path.Combine(Environment.SystemDirectory,"notepad.exe"),Path.Combine(Environment.SystemDirectory,"calc.exe")});int j=0;foreach(var x in current.Elements())x.SetAttributeValue("name",new[]{"桌面","文档","记事本","计算器"}[j++]);save();refresh();}
showStats=(bool?)root.Attribute("showStats")??true;
var toggleStats=statsButton=new Button{Text=showStats?"隐藏监控":"显示监控",Bounds=new Rectangle(6,350,103,34),FlatStyle=FlatStyle.Flat};
toggleStats.FlatAppearance.BorderSize=0;Controls.Add(toggleStats);
toggleStats.Click+=delegate{showStats=!showStats;toggleStats.Text=showStats?"隐藏监控":"显示监控";root.SetAttributeValue("showStats",showStats);ResizeStats();save();};
LoadStyle();InitSizing();}}


















