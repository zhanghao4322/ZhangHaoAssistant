using System;
using System.Drawing;
using System.Windows.Forms;

partial class Launch
{
    Action ShortcutControls(Sheet f,Button saveButton)
    {
        Keys pending=shortcut!=null&&shortcut.Active?shortcut.Current:Keys.None;
        bool recording=false;
        var title=new Label{Text="呼出与隐藏",Font=Weight,Bounds=new Rectangle(21,373,200,30),TextAlign=ContentAlignment.MiddleLeft};
        var reset=ActionButton("恢复默认",DialogResult.None,295,373,90);
        reset.Height=30;reset.TextAlign=ContentAlignment.MiddleRight;reset.Font=Small;
        var record=option("",21,407,364);
        record.AccessibleName="录制快捷键";
        record.Padding=new Padding(10,0,0,0);
        var help=new Label{Font=Small,Bounds=new Rectangle(21,449,370,27),TextAlign=ContentAlignment.MiddleLeft};
        f.Controls.AddRange(new Control[]{title,reset,record,help});
        Action draw=delegate{
            reset.BackColor=bg;reset.ForeColor=mint;reset.FlatAppearance.MouseOverBackColor=surface;
            record.BackColor=recording?mint:surface;
            record.ForeColor=recording?bg:ink;
            record.Text=recording?"请按下组合键…":PanelShortcut.Display(pending);
            record.FlatAppearance.MouseOverBackColor=recording?mint:ColorBlend(surface,mint,0.12f);
            help.ForeColor=muted;
            help.Text=recording?"按住 Ctrl、Alt 或 Shift 再按其他键，Esc 取消。":
                pending==Keys.None?"连续轻按两次 Ctrl，即可呼出或隐藏面板。":"保存后全局生效。请避开常用的编辑快捷键。";
            record.Invalidate();
        };
        record.Paint+=(o,e)=>TextRenderer.DrawText(e.Graphics,recording?"取消录制":"录制快捷键",Small,
            new Rectangle(255,0,93,record.Height),recording?bg:mint,
            TextFormatFlags.VerticalCenter|TextFormatFlags.Right|TextFormatFlags.SingleLine);
        Action stop=delegate{
            recording=false;capture=null;f.CommandKey=null;
            saveButton.Enabled=true;draw();
        };
        Action<Keys> accept=combo=>{
            if(!recording||!f.ContainsFocus)return;
            var key=combo&Keys.KeyCode;
            if(key==Keys.Escape){stop();return;}
            if(PanelShortcut.Modifier(key))return;
            string problem=PanelShortcut.Validate(combo);
            if(problem!=null){help.ForeColor=warning;help.Text=problem;return;}
            pending=combo;stop();
        };
        record.Click+=delegate{
            if(recording){stop();return;}
            recording=true;saveButton.Enabled=false;
            capture=accept;
            f.CommandKey=combo=>{accept(combo);return true;};
            draw();
        };
        reset.Click+=delegate{pending=Keys.None;stop();};
        f.Deactivate+=delegate{if(recording)stop();};
        f.FormClosed+=delegate{capture=null;f.CommandKey=null;};
        saveButton.Click+=delegate{
            if(recording)return;
            string error=shortcut==null?"请重新启动助手，再设置快捷键。":shortcut.Apply(pending);
            if(error!=null){
                help.ForeColor=warning;help.Text=error;return;
            }
            root.SetAttributeValue("panelHotkey",pending==Keys.None?(object)null:(int)pending);
            UpdateShortcutLabel();
            f.DialogResult=DialogResult.OK;
        };
        return draw;
    }
}
