$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$pf = ${env:ProgramFiles(x86)}
if (!$pf) { $pf = $env:ProgramFiles }
$ref = Join-Path $pf 'Reference Assemblies\Microsoft\Framework\v3.0'
$csc = Join-Path $env:windir 'Microsoft.NET\Framework\v3.5\csc.exe'
$out = Join-Path $here 'out'
New-Item $out -ItemType Directory -Force | Out-Null
if ($args -contains '-release') {
    $version = [regex]::Match([IO.File]::ReadAllText("$here\App.cs"), 'AssemblyVersion\("(\d+\.\d+\.\d+)\.\d+"\)').Groups[1].Value
    if (!$version -or ![IO.File]::ReadAllText("$here\TOKEN_USAGE.md").Contains("| v$version |")) {
        throw 'Record development usage for this version in TOKEN_USAGE.md before release.'
    }
}
$flags = @('/nologo','/platform:x86','/optimize+','/codepage:65001','/warn:4',
    "/r:$ref\PresentationCore.dll", "/r:$ref\PresentationFramework.dll", "/r:$ref\WindowsBase.dll",
    "/r:$ref\UIAutomationClient.dll", "/r:$ref\UIAutomationTypes.dll",
    "/r:$pf\Reference Assemblies\Microsoft\Framework\v3.5\System.Web.Extensions.dll",'/r:System.Security.dll',
    "/win32icon:$here\app.ico", "/resource:$here\app.ico,app.ico", "$here\Strings.cs", "$here\Core.cs", "$here\App.cs", "$here\Tools.cs", "$here\Browser.cs")

# Translate complete XML values, never markup or user data. Both EXEs embed their own view.
$labels = @{}
foreach ($line in [IO.File]::ReadAllLines("$here\Main.en.tsv")) {
    $pair = $line.Split("`t")
    if ($pair.Count -ne 2 -or !$pair[1]) { throw "Invalid translation: $line" }
    $labels.Add($pair[0], $pair[1])
}
$view = New-Object System.Xml.XmlDocument
$view.Load("$here\Main.xaml")
foreach ($node in $view.SelectNodes('//@* | //text()')) {
    if ($labels.ContainsKey($node.Value)) { $node.Value = $labels[$node.Value] }
    if ($node.Value -match '[\u3400-\u9fff]') { throw "Untranslated label: $($node.Value)" }
}
$view.Save("$out\Main.en.xaml")
foreach ($suffix in '', '-en') {
    $viewFlags = @("/resource:$here\Main.xaml,Main.xaml")
    if ($suffix) { $viewFlags = @('/define:ENGLISH', "/resource:$out\Main.en.xaml,Main.xaml") }
    & $csc /target:winexe "/out:$out\Win7Assistant$suffix.exe" @viewFlags @flags
    if ($LASTEXITCODE) { throw 'Build failed' }
    if ($args -contains '-test') {
        & $csc /target:exe /main:Checks "/out:$out\Checks$suffix.exe" @viewFlags @flags "$here\Checks.cs"
        if ($LASTEXITCODE) { throw 'Test build failed' }
        & "$out\Checks$suffix.exe"
        if ($LASTEXITCODE) { throw 'Tests failed' }
    }
}
