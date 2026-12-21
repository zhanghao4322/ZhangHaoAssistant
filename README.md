# 张浩电脑助手

Windows 中文桌面启动器。把常用应用、文件和目录按组摆放，拖到屏幕边缘即可自动收起。面板底部可以显示处理器、内存、显卡、显存和硬盘温度。

**[下载 Windows 单文件版](https://github.com/zhanghao4322/ZhangHaoAssistant/releases/latest/download/ZhangHaoAssistant.exe)**　[使用说明（Word）](docs/张浩电脑助手使用说明.docx)　[所有版本](https://github.com/zhanghao4322/ZhangHaoAssistant/releases)

## 快速上手

1. 下载并双击 `ZhangHaoAssistant.exe`。按 **Ctrl + Alt + 空格** 显示或隐藏面板。再次运行程序会唤起原窗口。
2. 把应用、快捷方式、文件或文件夹拖到左侧分组。单击图标打开，按 **Ctrl + F** 搜索。把图标拖到其他分组后，面板仍停留在原分组。
3. 拖动标题栏到主屏幕的边缘或角落。鼠标移开后面板收起，移回停靠位置展开。右上角菜单的“设置”可以更换主题和调整速度。
4. 点击底部监控区查看本次运行的温度统计。硬件和驱动决定可用读数，“—”表示未获取到温度。
5. 点击 × 只隐藏面板。右击系统托盘图标可以切换“开机自启”或选择“退出”。

## 清理范围

**点击“垃圾清理”会直接删除符合条件的文件，不弹窗确认，也不进入回收站。** 仅在手动点击时执行。文件的创建和修改时间均需早于 7 天前，正在占用或扫描后发生变化的文件会跳过。

| 当前用户目录 | 文件类型 |
| --- | --- |
| `%LOCALAPPDATA%\Temp` | `.tmp`、`.temp` |
| `%LOCALAPPDATA%\D3DSCache` | `.cache` |
| `%LOCALAPPDATA%\NVIDIA\DXCache` | `.nvph` |

## 配置与构建

分组、快捷入口和偏好保存在当前用户的注册表 `HKCU\Software\ZhangHaoAssistant` 下。复制 EXE 到其他电脑时，个人配置留在原电脑。移动 EXE 后，如需自启，请在新位置重新开关“开机自启”。

在装有 .NET Framework 4.8 的 Windows 上，下载源码并在项目根目录打开 PowerShell，运行以下命令。

```powershell
.\Build.ps1
```

默认生成 AnyCPU 版 `张浩电脑助手.exe`，也可以使用 `-Platform x86` 或 `-Platform x64` 指定架构。程序使用系统提供的 .NET Framework 和硬件驱动。
