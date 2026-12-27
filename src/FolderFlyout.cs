using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Linq;

partial class Launch
{
    FolderFlyout flyout;

    // A child of the panel, so a drag never needs a second window or focus.
    sealed class FolderFlyout : Control
    {
        const int Header=36, Row=33, Footer=29, Dwell=420;
        const int None=-1, Here=-2, Back=-3, Previous=-4, Next=-5;
        sealed class Level
        {
            public string Path;
            public string[] Children;
            public int First;
        }
        readonly Stack<Level> levels=new Stack<Level>();
        readonly Launch panel;
        readonly Timer timer=new Timer();
        Action pending;
        int ticket,hot=None;
        string rootPath;
        Point anchor,pointer,holdAt;
        bool leaving,holding;
        int PageSize {get{return Math.Max(1,Math.Min(7,(panel.grid.Height-Header-Footer-6)/Row));}}
        Level Current {get{return levels.Peek();}}
        int Count {get{return Math.Min(PageSize,Current.Children.Length-Current.First);}}
        public string Destination {get;private set;}

        public FolderFlyout(Launch owner)
        {
            panel=owner;
            DoubleBuffered=true;TabStop=false;Visible=false;AllowDrop=true;
            AccessibleName="子文件夹";
            timer.Tick+=delegate{
                timer.Stop();
                var action=pending;pending=null;
                if(action!=null)action();
            };
            DragEnter+=Over;DragOver+=Over;
            DragLeave+=delegate{panel.ClearDrop(true);};
            DragDrop+=Drop;
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){++ticket;timer.Dispose();}
            base.Dispose(disposing);
        }
        void Schedule(int ms,Action action)
        {
            ++ticket;timer.Stop();pending=action;
            if(action!=null){timer.Interval=ms;timer.Start();}
        }
        void SelectPath(string path)
        {
            if(Destination==path)return;
            Destination=path;
            panel.UpdateTitle();
        }
        public void CloseList()
        {
            Schedule(0,null);Hide();levels.Clear();rootPath=null;
            leaving=holding=false;hot=None;SelectPath(null);
        }
        public void LeaveSoon()
        {
            if(leaving||rootPath==null)return;
            if(!Visible){CloseList();return;}
            // OLE sends DragLeave to the grid before DragEnter on this control.
            leaving=true;hot=None;holding=false;SelectPath(null);
            Schedule(300,CloseList);Invalidate();
        }
        public void HoverRoot(ListViewItem row,DragEventArgs e)
        {
            if(row==null){LeaveSoon();return;}
            string path=DirectoryPath(((XElement)row.Tag).Value);
            if(rootPath==path){
                if(leaving){leaving=false;Schedule(0,null);}
                if(!Visible)anchor=panel.PointToClient(new Point(e.X,e.Y));
                return;
            }
            CloseList();
            rootPath=path;
            anchor=panel.PointToClient(new Point(e.X,e.Y));
            Schedule(Dwell,()=>Expand(path));
        }
        // Only enumerate one level. A slow or inaccessible folder must not
        // stall drag feedback or reopen after the user has moved elsewhere.
        async void Expand(string path)
        {
            int request=ticket;
            string[] paths;
            try{
                paths=await Task.Run(()=>new DirectoryInfo(path).EnumerateDirectories()
                    .Where(d=>(d.Attributes&(FileAttributes.Hidden|FileAttributes.System))==0)
                    .Select(d=>d.FullName).OrderBy(s=>s,StringComparer.CurrentCultureIgnoreCase).ToArray());
            }catch(Exception){return;}
            if(IsDisposed||request!=ticket||paths.Length==0||!panel.Visible||!panel.foldersActive)return;
            bool nested=levels.Count!=0;
            levels.Push(new Level{Path=path,Children=paths});
            ArrangeList(nested);
            if(nested)Hold(Here);
        }
        void ArrangeList(bool nested)
        {
            var area=panel.grid.Bounds;
            bool right=anchor.X<=area.Left+area.Width/2;
            int available=right?area.Right-anchor.X:anchor.X-area.Left;
            int gap=Math.Min(39,Math.Max(15,available-129));
            int width=Math.Min(248,available-gap-3);
            int height=Header+Count*Row+4+(Current.Children.Length>PageSize?Footer:0);
            // Never uncover a different icon under the cursor when the list shrinks.
            if(nested){
                int keep=panel.PointToClient(pointer).Y-Top+12;
                height=Math.Max(height,Math.Min(Height,keep));
            }
            int x=right?anchor.X+gap:anchor.X-gap-width;
            int y=Math.Max(area.Top,Math.Min(nested?Top:anchor.Y-Header-Row/2,area.Bottom-height));
            SetBounds(x,y,width,height);
            BringToFront();Show();Invalidate();
        }
        bool NearHold(Point p){return Math.Abs(p.X-holdAt.X)<=5&&Math.Abs(p.Y-holdAt.Y)<=5;}
        int Hit(Point p)
        {
            if(!ClientRectangle.Contains(p))return None;
            if(holding&&NearHold(PointToScreen(p)))return hot;
            if(p.Y<Header)return levels.Count>1&&p.X<37?Back:Here;
            int index=(p.Y-Header)/Row;
            if(index<Count)return Current.First+index;
            if(Current.Children.Length>PageSize&&p.Y>=Height-Footer){
                if(p.X<Width/3&&Current.First>0)return Previous;
                if(p.X>=Width*2/3&&Current.First+Count<Current.Children.Length)return Next;
            }
            return None;
        }
        string PathAt(int index)
        {
            return index==Here?Current.Path:index>=0?Current.Children[index]:null;
        }
        void Hold(int index)
        {
            // A stationary pointer still targets the folder just expanded,
            // never the unrelated row that appeared under it.
            holding=true;holdAt=pointer;hot=index;
            SelectPath(index==Here&&panel.CanSortInto(Current.Path)?Current.Path:null);
            Invalidate();
        }
        void Navigate()
        {
            if(hot==Back)levels.Pop();
            else Current.First+=hot==Next?PageSize:-PageSize;
            ArrangeList(true);Hold(None);
        }
        string[] Sources(DragEventArgs e)
        {
            if((e.AllowedEffect&DragDropEffects.Move)==0||panel.sortingFiles||!panel.foldersActive)return null;
            if(panel.moving!=null){
                if(panel.moving.Parent!=panel.folders||panel.dragId==null||
                    !String.Equals(panel.dragId,e.Data.GetData(IconFormat) as string,StringComparison.Ordinal))return null;
                return new[]{panel.moving.Value};
            }
            return e.Data.GetData(DataFormats.FileDrop) as string[];
        }
        void Over(object sender,DragEventArgs e)
        {
            e.Effect=DragDropEffects.None;
            if(!Visible||levels.Count==0)return;
            if(leaving){leaving=false;Schedule(0,null);}
            if(panel.dragPaths==null){
                string[] paths=Sources(e);
                if(paths==null){CloseList();return;}
                panel.InspectDrag(paths);
            }
            pointer=new Point(e.X,e.Y);
            int index=Hit(PointToClient(pointer));
            if(index!=hot||holding&&!NearHold(pointer)){
                holding=false;hot=index;Schedule(0,null);
                string path=PathAt(index);
                SelectPath(path!=null&&panel.CanSortInto(path)?path:null);
                if(index>=0&&panel.dragPaths.Any(p=>!Within(path,p)))Schedule(Dwell,()=>Expand(path));
                else if(index==Back||index==Previous||index==Next)Schedule(Dwell,Navigate);
                Invalidate();
            }
            if(Destination!=null&&(e.AllowedEffect&DragDropEffects.Move)!=0)e.Effect=DragDropEffects.Move;
        }
        void Drop(object sender,DragEventArgs e)
        {
            e.Effect=DragDropEffects.None;
            var path=Destination;
            var sources=Sources(e);
            bool valid=Visible&&levels.Count>0&&path!=null&&sources!=null&&
                path==PathAt(Hit(PointToClient(new Point(e.X,e.Y))));
            panel.ClearDrop();
            if(valid)panel.SortFiles(sources,path);
        }
        void LabelAt(Graphics g,string text,Font font,Color color,int x,int y,int w,int h,bool center=false)
        {
            TextRenderer.DrawText(g,text,font,new Rectangle(x,y,w,h),color,TextFormatFlags.VerticalCenter|
                TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|
                TextFormatFlags.NoPadding|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(levels.Count==0)return;
            var g=e.Graphics;
            g.Clear(panel.bg);
            using(var outline=new Pen(ColorBlend(panel.bg,panel.mint,0.40f)))
                g.DrawRectangle(outline,0,0,Width-1,Height-1);
            using(var brush=new SolidBrush(hot==Here?panel.mint:panel.surface))
                g.FillRectangle(brush,1,1,Width-2,Header-1);
            var title=hot==Here?panel.bg:panel.mint;
            LabelAt(g,levels.Count>1?"\uE72B":"\uED25",Symbols,hot==Back?panel.ink:title,0,0,37,Header,true);
            LabelAt(g,new DirectoryInfo(Current.Path).Name,Weight,title,37,0,Width-44,Header);
            for(int i=0;i<Count;i++){
                int n=Current.First+i,y=Header+i*Row;
                bool selected=hot==n;
                if(selected)using(var brush=new SolidBrush(panel.surface))g.FillRectangle(brush,5,y+1,Width-10,Row-2);
                LabelAt(g,"\uED25",Symbols,panel.mint,2,y,35,Row,true);
                LabelAt(g,Path.GetFileName(Current.Children[n]),selected?Weight:Body,panel.ink,37,y,Width-46,Row);
            }
            if(Current.Children.Length<=PageSize)return;
            int pages=(Current.Children.Length-1)/PageSize+1;
            int w=Width/3,top=Height-Footer;
            if(hot==Previous||hot==Next)using(var shade=new SolidBrush(panel.surface))
                g.FillRectangle(shade,hot==Previous?4:Width-w,top,w-4,Footer-3);
            if(Current.First>0)LabelAt(g,"\uE76B",Symbols,hot==Previous?panel.ink:panel.mint,0,top,w,Footer,true);
            if(Current.First+Count<Current.Children.Length)LabelAt(g,"\uE76C",Symbols,hot==Next?panel.ink:panel.mint,Width-w,top,w,Footer,true);
            LabelAt(g,(Current.First/PageSize+1)+" / "+pages,Small,panel.muted,w,top,Width-2*w,Footer,true);
        }
    }
}
