using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
partial class Launch{
public List<History> sensors=new List<History>();
public DateTime updated;
public Action scan;
public void Temperatures(){
if(!Enabled)return;OpenPanel();
using(var f=new Sheet(this,"温度统计",742,Math.Max(330,Math.Min(395,Screen.PrimaryScreen.WorkingArea.Height-20))))
using(var tick=new Timer{Interval=1000}){
var status=new Label{Bounds=new Rectangle(20,63,565,34),ForeColor=muted,Font=Small,TextAlign=ContentAlignment.MiddleLeft};
var rescan=option("重新扫描",619,63,104);rescan.BackColor=surface;rescan.ForeColor=ink;
var list=new ListView{Bounds=new Rectangle(19,106,704,f.Height-160),View=View.Details,ShowItemToolTips=true,FullRowSelect=true,
HeaderStyle=ColumnHeaderStyle.Nonclickable,MultiSelect=false,OwnerDraw=true,BackColor=bg,ForeColor=ink,BorderStyle=BorderStyle.None,Font=Small};
string[] heads={"硬件","设备或传感器","当前","最低","最高","平均"};
int[] widths={92,269,82,80,80,80};
for(int i=0;i<heads.Length;i++)list.Columns.Add(heads[i],widths[i],i<2?HorizontalAlignment.Left:HorizontalAlignment.Right);
var spacing=new ImageList{ImageSize=new Size(1,30)};list.SmallImageList=spacing;
Action<Graphics,Rectangle,int,string,Color,Color> cell=(g,r,col,text,fill,fg)=>{
using(var b=new SolidBrush(fill))g.FillRectangle(b,r);
r.Inflate(-6,0);TextRenderer.DrawText(g,text,Small,r,fg,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|(col<2?TextFormatFlags.Left:TextFormatFlags.Right));};
list.DrawColumnHeader+=(o,e)=>cell(e.Graphics,e.Bounds,e.ColumnIndex,e.Header.Text,surface,muted);
list.DrawItem+=(o,e)=>{};
list.DrawSubItem+=(o,e)=>cell(e.Graphics,e.Bounds,e.ColumnIndex,e.SubItem.Text,e.Item.Selected?surface:(e.ItemIndex%2==0?bg:endShade),e.ColumnIndex==2?mint:ink);
var note=new Label{Bounds=new Rectangle(21,f.Height-42,700,30),Font=Small,ForeColor=muted,Text="统计从本次启动开始。— 表示未读到温度。"};
DateTime seen=DateTime.MinValue;
Action refreshTable=delegate{
if(seen==updated&&seen!=DateTime.MinValue)return;seen=updated;
int ok=0;list.BeginUpdate();
while(list.Items.Count>sensors.Count)list.Items.RemoveAt(list.Items.Count-1);
for(int i=0;i<sensors.Count;i++){
var h=sensors[i];var r=h.entry;bool valid=!double.IsNaN(r.value);if(valid)ok++;
var values=new[]{r.group,r.name,h.Show(r.value),h.count>0?h.Show(h.low):"—",h.count>0?h.Show(h.high):"—",h.count>0?h.Show(h.total/h.count):"—"};
if(i==list.Items.Count)list.Items.Add(new ListViewItem(values));
else for(int j=0;j<6;j++)list.Items[i].SubItems[j].Text=values[j];
list.Items[i].ToolTipText=r.name+" · "+r.source+" · "+h.count+" 次有效采样";}
list.EndUpdate();
status.Text=seen==DateTime.MinValue?"正在扫描温度传感器…":string.Format("已读取 {0} 路温度     ·     {1:HH:mm:ss} 更新",ok,seen);};
rescan.Click+=delegate{status.Text="正在重新扫描…";if(scan!=null)scan();};
f.Controls.AddRange(new Control[]{status,rescan,list,note});
f.KeyPreview=true;f.KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Escape)f.Close();};
tick.Tick+=delegate{refreshTable();};tick.Start();refreshTable();f.ShowDialog(this);tick.Stop();list.SmallImageList=null;spacing.Dispose();}}
}

