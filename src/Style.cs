using System;
using System.Drawing;
using System.Windows.Forms;
partial class Launch{
public Action changed;
public Color ink=Color.White,muted,warning;
public Color accent{get{return mint;}}
int hover,openTicks=1,closeTicks=4,theme;
string[] names={"深海薄荷","午夜蓝","暮光紫","松林绿","琥珀黑","樱花粉","云雾白","暖沙色"};
string[] colors={
"172326 293C3F 91D5C2 E7F0ED B2C5C3 1C2D30 EBB887",
"161F30 293951 A2C3F5 E9EFF9 B4C2D6 1C273A F0BA90",
"241F2D 393244 CBB6EC F1EBF7 C6BBD1 2C2636 EEB593",
"1B2622 304239 B0D3AE E8F0E7 B8C9BD 223029 EAC390",
"24221F 403A32 E6C18B F5EFE5 CFC3B4 2F2B26 FCA98D",
"FCF8F8 F1E4E7 884C60 392D33 705C65 F7EFF0 9A472A",
"F8FAFC E4EBF2 355D78 222E39 516376 EFF3F7 A44828",
"FCF9F3 EEE6D7 79542F 39332C 695F51 F6F0E5 994226"};Color hex(string s){return ColorTranslator.FromHtml("#"+s);}
void paintStyle(int id){
theme=id;var c=colors[id].Split(' ');bg=hex(c[0]);surface=hex(c[1]);mint=hex(c[2]);ink=hex(c[3]);muted=hex(c[4]);endShade=hex(c[5]);startShade=bg;warning=hex(c[6]);
BackColor=bg;ForeColor=ink;
foreach(Control ctl in Controls){
ctl.BackColor=ctl==query?surface:ctl is Brand||ctl is Label||ctl is Button?Color.Transparent:bg;if(ctl is Button){var btn=(Button)ctl;btn.FlatAppearance.MouseOverBackColor=surface;btn.FlatAppearance.MouseDownBackColor=surface;}
ctl.ForeColor=ctl is Button?muted:ink;}
foreach(var menu in themeMenus){menu.BackColor=bg;menu.ForeColor=ink;menu.Invalidate();}gradient();Invalidate(true);if(changed!=null)changed();}
const int DefaultTheme=6; // 云雾白
void LoadStyle(){
openTicks=Math.Max(1,Math.Min(20,(int?)root.Attribute("openTicks")??1));
closeTicks=Math.Max(1,Math.Min(40,(int?)root.Attribute("closeTicks")??4));
int id=(int?)root.Attribute("theme")??DefaultTheme;paintStyle(id>=0&&id<names.Length?id:DefaultTheme);}
Button option(string caption,int x,int y,int w){
var b=new Button{Text=caption,Bounds=new Rectangle(x,y,w,36),FlatStyle=FlatStyle.Flat,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(10,0,0,0)};
b.FlatAppearance.BorderSize=0;return b;}
public void Settings(){
if(!Enabled)return;
OpenPanel();int old=theme;
using(var f=new Sheet(this,"设置",406,530))
using(var picker=new ContextMenuStrip{Renderer=new PaletteRenderer(this),Font=Body}){
var choices=new Button[names.Length];
var ok=ActionButton("保存",DialogResult.None,287,479,97);
var cancel=ActionButton("取消",DialogResult.Cancel,181,479,96);
f.Controls.AddRange(new Control[]{ok,cancel});f.AcceptButton=ok;f.CancelButton=cancel;
f.Controls.Add(new Label{Text="界面配色",Font=Weight,Bounds=new Rectangle(21,69,260,24)});
int[][] ticks={new[]{1,4,8,16},new[]{1,2,4,8,16,32}};
var values=new[]{openTicks,closeTicks};
var speeds=new Button[2];
Func<int,string> fmt=t=>t==1?"立即":"约 "+(t*15)+" 毫秒";
var drawShortcut=ShortcutControls(f,ok);
Action style=delegate{drawShortcut();
f.Apply();picker.BackColor=bg;picker.ForeColor=ink;
ok.BackColor=mint;ok.ForeColor=bg;cancel.BackColor=surface;cancel.ForeColor=ink;
foreach(var b in speeds){b.BackColor=surface;b.ForeColor=ink;}
foreach(var b in choices){b.BackColor=surface;b.ForeColor=ink;b.FlatAppearance.MouseOverBackColor=ColorBlend(surface,mint,0.12f);b.Invalidate();}
};
for(int i=0;i<names.Length;i++){
int id=i;var c=colors[id].Split(' ');
var b=option(names[id],21+i%2*187,99+i/2*43,177);
b.Padding=new Padding(36,0,0,0);b.Paint+=(o,e)=>{
var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
using(var outer=new SolidBrush(hex(c[0])))g.FillEllipse(outer,12,9,18,18);
using(var sample=new SolidBrush(hex(c[2])))g.FillEllipse(sample,16,13,10,10);
using(var p=new Pen(Color.FromArgb(60,muted)))g.DrawEllipse(p,12,9,18,18);
if(theme==id){
using(var pen=new Pen(mint)){g.DrawRectangle(pen,0,0,b.Width-1,b.Height-1);}
TextRenderer.DrawText(g,"\uE73E",Symbols,new Rectangle(b.Width-30,0,26,b.Height),mint,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);}
};
b.Click+=delegate{paintStyle(id);style();};choices[i]=b;f.Controls.Add(b);}
for(int j=0;j<2;j++){
int index=j,y=282+j*45;
f.Controls.Add(new Label{Text=j==0?"贴边展开":"移开收起",TextAlign=ContentAlignment.MiddleLeft,Bounds=new Rectangle(21,y,130,36)});
var box=option(fmt(values[j]),181,y,204);
box.Paint+=(o,e)=>TextRenderer.DrawText(e.Graphics,"\uE70D",Symbols,new Rectangle(171,0,30,36),muted,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
box.Click+=delegate{
picker.Items.Clear();
foreach(int t in ticks[index]){
var item=new ToolStripMenuItem(fmt(t)){Checked=t==values[index],AutoSize=false,Size=new Size(202,30)};
item.Click+=delegate{values[index]=t;box.Text=fmt(t);};picker.Items.Add(item);}
picker.Show(box,new Point(0,box.Height));};
speeds[j]=box;f.Controls.Add(box);}
style();
if(f.ShowDialog(this)==DialogResult.OK){
openTicks=values[0];closeTicks=values[1];
root.SetAttributeValue("theme",theme);root.SetAttributeValue("openTicks",openTicks);root.SetAttributeValue("closeTicks",closeTicks);save();}
else paintStyle(old);
}}
static Color ColorBlend(Color a,Color b,float w){return Color.FromArgb((int)(a.R+(b.R-a.R)*w),(int)(a.G+(b.G-a.G)*w),(int)(a.B+(b.B-a.B)*w));}
}

