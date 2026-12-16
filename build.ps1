$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$pf = ${env:ProgramFiles(x86)}
if (!$pf) { $pf = $env:ProgramFiles }
$ref = Join-Path $pf 'Reference Assemblies\Microsoft\Framework\v3.0'
$csc = Join-Path $env:windir 'Microsoft.NET\Framework\v3.5\csc.exe'
$out = Join-Path $here 'out'
New-Item $out -ItemType Directory -Force | Out-Null
$flags = @('/nologo','/platform:x86','/optimize+','/codepage:65001','/warn:4',
    "/r:$ref\PresentationCore.dll", "/r:$ref\PresentationFramework.dll", "/r:$ref\WindowsBase.dll",
    "/r:$ref\UIAutomationClient.dll", "/r:$ref\UIAutomationTypes.dll",
    "/r:$pf\Reference Assemblies\Microsoft\Framework\v3.5\System.Web.Extensions.dll",'/r:System.Security.dll',"/resource:$here\Main.xaml,Main.xaml",
    "/win32icon:$here\app.ico", "/resource:$here\app.ico,app.ico", "$here\Core.cs", "$here\App.cs", "$here\Tools.cs", "$here\Browser.cs")
& $csc /target:winexe "/out:$out\Win7Assistant.exe" @flags
if ($LASTEXITCODE) { throw 'Build failed' }
if ($args -contains '-test') {
    & $csc /target:exe /main:Checks "/out:$out\Checks.exe" @flags "$here\Checks.cs"
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & "$out\Checks.exe"
    if ($LASTEXITCODE) { throw 'Tests failed' }
}
