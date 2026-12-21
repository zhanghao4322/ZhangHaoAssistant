using System;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.IO;
partial class Launch{
[ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ImageFactory{[PreserveSig]int GetImage(Size size,uint flags,out IntPtr bitmap);}
[DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
static extern int SHCreateItemFromParsingName(string path,IntPtr ctx,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out ImageFactory factory);
[DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
[StructLayout(LayoutKind.Sequential)]struct NativeBitmap{public int type,width,height,stride;public ushort planes,bits;public IntPtr data;}
[DllImport("gdi32.dll",EntryPoint="GetObjectW")]static extern int ReadBitmap(IntPtr h,int size,out NativeBitmap bmp);
Bitmap shellImage(string path){
ImageFactory f=null;IntPtr h=IntPtr.Zero;
try{
Guid id=typeof(ImageFactory).GUID;
if(SHCreateItemFromParsingName(path,IntPtr.Zero,ref id,out f)==0&&f.GetImage(new Size(48,48),Directory.Exists(path)?0u:4u,out h)==0&&h!=IntPtr.Zero){
NativeBitmap b;
if(ReadBitmap(h,Marshal.SizeOf(typeof(NativeBitmap)),out b)>0&&b.bits==32&&b.data!=IntPtr.Zero){
using(var raw=new Bitmap(b.width,b.height,b.stride,PixelFormat.Format32bppPArgb,b.data)){
var copy=new Bitmap(32,32,PixelFormat.Format32bppPArgb);
using(var g=Graphics.FromImage(copy)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(raw,new Rectangle(0,0,32,32));}
copy.RotateFlip(RotateFlipType.RotateNoneFlipY);return copy;}}
return Image.FromHbitmap(h);}
}catch(COMException){}finally{if(h!=IntPtr.Zero)DeleteObject(h);if(f!=null)Marshal.ReleaseComObject(f);}
Info info;SHGetFileInfo(path,0,out info,(uint)Marshal.SizeOf(typeof(Info)),0x100);
if(info.h==IntPtr.Zero)return SystemIcons.Application.ToBitmap();
try{return Icon.FromHandle(info.h).ToBitmap();}finally{DestroyIcon(info.h);}}
Color startShade,endShade;
LinearGradientBrush wash(int offset){return new LinearGradientBrush(new Rectangle(0,-offset,Width,Math.Max(1,Height)),startShade,endShade,LinearGradientMode.Vertical);}
protected override void OnPaintBackground(PaintEventArgs e){using(var b=wash(0))e.Graphics.FillRectangle(b,ClientRectangle);}

void gradient(){
if(root==null||grid.Width<1)return;



var img=new Bitmap(grid.Width+16,grid.Height+16);
using(var g=Graphics.FromImage(img))using(var brush=wash(grid.Top))g.FillRectangle(brush,0,0,img.Width,img.Height);
var old=grid.BackgroundImage;grid.BackgroundImage=img;SendMessage(grid.Handle,0x1026,IntPtr.Zero,new IntPtr(-1));if(old!=null)old.Dispose();
groups.Height=Math.Max(37,Math.Min(GroupLimit,groups.Items.Count)*37);
Invalidate(true);}
}



