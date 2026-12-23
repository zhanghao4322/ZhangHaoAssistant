# 张浩电脑助手

Windows 中文桌面启动器。把常用应用、文件和目录按组摆放，拖到屏幕边缘即可自动收起。面板底部可以显示处理器、内存、显卡、显存和硬盘温度。

**[下载 Windows 单文件版](https://github.com/zhanghao4322/ZhangHaoAssistant/releases/latest/download/ZhangHaoAssistant.exe)**　[使用说明（Word）](docs/张浩电脑助手使用说明.docx)　[所有版本](https://github.com/zhanghao4322/ZhangHaoAssistant/releases)

## 首次运行

只需下载上面的 EXE。若电脑已安装 .NET Framework 4.8 或更高版本，助手直接启动，无需联网检查更新。缺少运行环境时，助手会启动随附的[微软 .NET Framework 4.8 联网安装程序](https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/net48)。请保持联网，在 Windows 弹出管理员授权时核对发布者并确认。

安装成功后助手会自动打开。如果安装程序要求重启，请先保存工作，重启电脑后再次打开助手。取消安装后，可以在准备好时重新运行 EXE。

## 快速上手

1. 下载并双击 `ZhangHaoAssistant.exe`。按 **Ctrl + Alt + 空格** 显示或隐藏面板。再次运行程序会唤起原窗口。
2. 把应用、快捷方式、文件或文件夹拖到左侧分组。单击图标打开，按 **Ctrl + F** 搜索。把图标拖到其他分组后，面板仍停留在原分组。
3. 拖动标题栏到主屏幕的边缘或角落。鼠标移开后面板收起，移回停靠位置展开。右上角菜单的“设置”可以更换主题和调整速度。
4. 点击底部监控区查看本次运行的温度统计。硬件和驱动决定可用读数，“—”表示未获取到温度。
5. 点击 × 只隐藏面板。右击系统托盘图标可以切换“开机自启”或选择“退出”。

拖入 Windows 快捷方式（`.lnk`）时，图标使用快捷方式的名字。解析成功后，助手会记住实际目标、参数和工作目录，移走快捷方式仍可打开。无法解析时保留原链接。旧版添加的快捷方式可以重新拖入原分组来更新。

## 图标右键菜单

- 右击图标可选择“以管理员身份运行”“打开新窗口”“打开文件位置”或“通过其他应用打开”。不可用的操作会显示为灰色。仅支持单窗口的应用可能会回到已有窗口。
- 用“复制”或 **Ctrl + C** 复制图标。切换分组后右击空白处选“粘贴图标”，也可以按 **Ctrl + V**。如需移动，选择“移至分组”。
- “添加”可选应用、快捷方式、文件或文件夹。“编辑”可更改名称和目标。“删除”仅从助手中移除图标，保留原文件。

## 清理范围

**点击“垃圾清理”会直接删除符合条件的文件，不弹窗确认，也不进入回收站。** 仅在手动点击时执行。文件的创建和修改时间均需早于 7 天前，正在占用或扫描后发生变化的文件会跳过。

| 当前用户目录 | 文件类型 |
| --- | --- |
| `%LOCALAPPDATA%\Temp` | `.tmp`、`.temp` |
| `%LOCALAPPDATA%\D3DSCache` | `.cache` |
| `%LOCALAPPDATA%\NVIDIA\DXCache` | `.nvph` |

## 配置与构建

分组、快捷入口和偏好保存在当前用户的注册表 `HKCU\Software\ZhangHaoAssistant` 下。复制 EXE 到其他电脑时，个人配置留在原电脑。移动 EXE 后，如需自启，请在新位置重新开关“开机自启”。

启动器将助手主程序保存在 `%LOCALAPPDATA%\ZhangHaoAssistant\app` 下的版本子目录。首次启动或启动新版本时需要该目录的写入权限。只有缺少运行环境时才会释放并调用微软安装程序。助手本身以普通用户权限运行。

### 从源码编译

在 Windows 上准备 .NET Framework 4.8 的 C# 编译器和 [Zig 0.13.0](https://ziglang.org/download/)。将 Zig 加入 PATH 后，在项目根目录用 PowerShell 运行：

```powershell
.\Build.ps1 -Test
```

脚本从微软官方下载联网安装程序，核对 SHA-256 和 Microsoft Corporation 签名，再将其与助手一起编入启动器。可以使用 `-WebInstaller` 指定已下载的官方文件，校验规则相同。使用 `-Zig` 可指定 zig.exe 路径。

默认输出为 `张浩电脑助手.exe`。原生启动器为 x86，助手主体为 AnyCPU，支持用 `-Platform x86` 或 `-Platform x64` 指定主体架构。`-Test` 会模拟版本判断和安装结果，并检查资源与签名，不会在构建机上安装 .NET。
