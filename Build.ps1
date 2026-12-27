param(
    [ValidateSet("anycpu","x86","x64")]
    [string]$Platform="anycpu",
    [string]$Output=(Join-Path $PSScriptRoot "张浩电脑助手.exe"),
    [string]$Zig="zig",
    [string]$WebInstaller,
    [switch]$Test
)
$ErrorActionPreference="Stop"
$compiler=@("Framework64","Framework","FrameworkArm64") | ForEach-Object {
    Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319\csc.exe"
} | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$compiler) {throw "找不到 .NET Framework 4.x C# 编译器。"}
$Zig=(Get-Command $Zig -CommandType Application).Source
$outputFile=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
$work=Join-Path $PSScriptRoot ".build"
New-Item -ItemType Directory -Path $work -Force | Out-Null
$setup=Join-Path $work "ndp48-web.exe"
if ($WebInstaller) {
    $from=(Resolve-Path -LiteralPath $WebInstaller).Path
    if ($from -ne $setup){Copy-Item -LiteralPath $from -Destination $setup -Force}
} elseif (!(Test-Path -LiteralPath $setup)) {
    Invoke-WebRequest -UseBasicParsing "https://go.microsoft.com/fwlink/?LinkId=2085155" -OutFile $setup
}
$pin="0BBA3094588C4BFEC301939985222A20B340BF03431563DEC8B2B4478B06FFFA"
if ((Get-FileHash $setup -Algorithm SHA256).Hash -ne $pin) {throw "微软安装包校验失败。"}
$signature=Get-AuthenticodeSignature $setup
if ($signature.Status -ne "Valid" -or $signature.SignerCertificate.Subject -notlike "CN=Microsoft Corporation,*") {
    throw "微软签名验证失败。"
}
$managed=Join-Path $work "Assistant.exe"
Push-Location (Join-Path $PSScriptRoot "src")
try {
    $sources="Host.cs","Dock.cs","Style.cs","Visual.cs","Apps.cs","Palette.cs","Interface.cs","Native.cs","Sensors.cs","HeatView.cs","Moves.cs","Clean.cs","IconActions.cs","IconMenu.cs","Shortcuts.cs","FolderTab.cs","FolderDrop.cs","FolderFlyout.cs","PanelShortcut.cs","ShortcutEditor.cs"
    & $compiler /nologo /reference:Microsoft.VisualBasic.dll /codepage:65001 /optimize+ /platform:$Platform /win32icon:avatar.ico /target:winexe /out:$managed @sources
    if ($LASTEXITCODE) {throw "编译助手失败。"}
    Copy-Item avatar.ico -Destination $work -Force
} finally {Pop-Location}
Copy-Item "$PSScriptRoot\bootstrap\*" -Destination $work -Force
Push-Location $work
try {
    $id=(Get-FileHash $managed).Hash.Substring(0,20)
    ('#define BUILD_ID L"'+$id+'"') | Set-Content build-id.h -Encoding ASCII
    & $Zig rc /fo app.res launcher.rc
    if ($LASTEXITCODE) {throw "编译资源失败。"}
    $flags="cc","-target","x86-windows-gnu","-Os","-s","-municode","-luser32","-lshell32","-ladvapi32","-lwintrust"
    & $Zig @flags "-Wl,--subsystem,windows" launcher.c app.res -o package.exe
    if ($LASTEXITCODE) {throw "编译启动器失败。"}
    if ($Test) {
        & $Zig @flags tests.c app.res -o checks.exe
        if ($LASTEXITCODE) {throw "编译测试失败。"}
        & .\checks.exe
        if ($LASTEXITCODE) {throw "启动测试未通过。"}
    }
    Copy-Item package.exe -Destination $outputFile -Force
    Write-Output $outputFile
} finally {Pop-Location}
