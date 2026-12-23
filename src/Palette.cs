using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
partial class Launch{
readonly List<ContextMenuStrip> themeMenus=new List<ContextMenuStrip>();
public void PaintWash(Graphics g,Rectangle r){using(var b=new LinearGradientBrush(r,startShade,endShade,LinearGradientMode.Vertical))g.FillRectangle(b,r);}
public ContextMenuStrip ThemeMenu(){
var menu=new ContextMenuStrip{BackColor=bg,ForeColor=ink,Renderer=new PaletteRenderer(this)};
menu.Font=Body;menu.ItemAdded+=(o,e)=>{var child=e.Item as ToolStripMenuItem;if(child!=null){child.Padding=new Padding(2,4,2,4);child.DropDownOpening+=delegate{var sub=child.DropDown;sub.BackColor=bg;sub.ForeColor=ink;sub.Font=Body;sub.Renderer=menu.Renderer;foreach(ToolStripItem entry in sub.Items)entry.Padding=new Padding(2,4,2,4);};}};themeMenus.Add(menu);return menu;}
class PaletteRenderer:ToolStripProfessionalRenderer{
Launch a;
public PaletteRenderer(Launch app){a=app;RoundedEdges=false;}
protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(a.bg);}
protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
Color ItemInk(ToolStripItem item){return item.Enabled?a.ink:ColorBlend(a.bg,a.muted,0.68f);}
protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
using(var brush=new SolidBrush(e.Item.Selected&&e.Item.Enabled?a.surface:a.bg))e.Graphics.FillRectangle(brush,new Rectangle(Point.Empty,e.Item.Size));
var glyph=e.Item.Tag as string;
if(glyph!=null)TextRenderer.DrawText(e.Graphics,glyph,Symbols,new Rectangle(6,0,24,e.Item.Height),ItemInk(e.Item),
TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);}
protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=ItemInk(e.Item);base.OnRenderItemText(e);}
protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){e.ArrowColor=a.muted;base.OnRenderArrow(e);}
protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){TextRenderer.DrawText(e.Graphics,"✓",a.Font,e.ImageRectangle,a.mint,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}
protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){using(var pen=new Pen(a.surface))e.Graphics.DrawLine(pen,8,3,e.Item.Width-8,3);}
protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){using(var pen=new Pen(a.surface))e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);}
}}

