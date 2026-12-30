# かんたん準備.bat から呼ばれる。-Out を付けると、画面を出さずに取り出す(確認用)
param([string]$Out = '', [string]$Cp1 = '', [string]$Cp2 = '', [switch]$NoCheck)
$ErrorActionPreference = 'Stop'
if ($ExecutionContext.SessionState.LanguageMode -ne 'FullLanguage') {
    Write-Host 'Windowsの「スマート アプリ コントロール」などの設定で、このツールの動作が制限されています。'
    Write-Host 'zipのプロパティで「許可する」に印を付けてから展開し直すと、動くことがあります。'
    exit 1
}
try {
    $refs = 'System.Windows.Forms', 'System.Drawing', 'System.Core', 'Microsoft.CSharp'
    Add-Type -TypeDefinition ([IO.File]::ReadAllText("$PSScriptRoot\Assist.cs", [Text.Encoding]::UTF8)) -ReferencedAssemblies $refs
    $manifest = New-Object 'Collections.Generic.Dictionary[string,string]'
    if (-not $NoCheck) {
        foreach ($line in [IO.File]::ReadAllLines("$PSScriptRoot\files.txt")) { if ($line) { $h, $n = $line -split ' ', 2; $manifest[$n] = $h } }
    }
    if (-not $Out) { [ComiPa.MainForm]::Open($PSScriptRoot, $manifest); exit 0 }

    $src = @{ 1 = $Cp1; 2 = $Cp2 }
    $x = New-Object ComiPa.Extractor
    $x.GetDisc = [Func[int, string]] { param($n) $p = [ComiPa.Disc]::FindIn($src[$n], $n); if (-not $p) { throw [ComiPa.AssistException]([ComiPa.Disc]::Why($src[$n], $n)) }; $p }
    $r = $x.Run($Out, $manifest)
    [ComiPa.Finish]::Launcher($PSScriptRoot, $Out)
    $r.GetEnumerator() | Sort-Object Key | ForEach-Object { "$($_.Value) $($_.Key)" }
}
catch {
    Write-Host 'うまくいきませんでした。この画面を写して、ツールをくれた人に見せてください。' -ForegroundColor Yellow
    Write-Host $_.Exception.GetBaseException().Message
    exit 1
}
