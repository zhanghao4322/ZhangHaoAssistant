param(
    [ValidateSet("anycpu", "x86", "x64")]
    [string]$Platform = "anycpu",
    [string]$Output = (Join-Path $PSScriptRoot "张浩电脑助手.exe")
)
$ErrorActionPreference = "Stop"
$compiler = @("Framework64","Framework","FrameworkArm64") | ForEach-Object {
    Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319\csc.exe"
} | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$compiler) { throw "找不到 .NET Framework 4.x C# 编译器。" }
$outputFile = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
Push-Location (Join-Path $PSScriptRoot "src")
try {
    $sources = "Host.cs","Dock.cs","Style.cs","Visual.cs","Apps.cs","Palette.cs","Interface.cs","Native.cs","Sensors.cs","HeatView.cs","Moves.cs","Clean.cs"
    & $compiler /nologo /optimize+ /platform:$Platform /win32icon:avatar.ico /target:winexe /out:$outputFile @sources
    if ($LASTEXITCODE -ne 0) { throw "编译失败" }
    Write-Output $outputFile
} finally {
    Pop-Location
}
