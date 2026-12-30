# CP2 のCD(または仮想ドライブのイメージ)を確かめてから、こみっくパーティーを起動する
# このゲームのBGMは「文字がいちばん若いCDドライブ」からしか鳴らない。CP2が別のドライブにあるときは、
# 遊んでいる間だけ B:(または A:)をCP2のドライブの別名にする。終わると元に戻す
param([switch]$Check)   # -Check: 起動せず、どのドライブを使うかだけ表示する(確認用)
$game = $PSScriptRoot
$title = 'こみっくパーティー'
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System.Text; using System.Runtime.InteropServices;
public static class DosDev {
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] public static extern bool DefineDosDevice(uint f, string n, string t);
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] public static extern uint QueryDosDevice(string n, StringBuilder b, int m);
}
"@
function Ask($text, $buttons) { [Windows.Forms.MessageBox]::Show($text, $title, $buttons, 'Information') }
function Get-Cd { [IO.DriveInfo]::GetDrives() | Where-Object { $_.DriveType -eq 'CDRom' } | Sort-Object Name }
function Find-Cp2 { Get-Cd | Where-Object { $_.IsReady -and (Test-Path -LiteralPath ($_.Name + '_SETUP.2')) } | Select-Object -First 1 }

if (Get-Process Comic -ErrorAction SilentlyContinue) { [void](Ask 'ゲームはすでに起動しています。' 'OK'); return }
$alias = $null; $dev = $null
try {
    $cd = Find-Cp2
    while (-not $cd -and -not $Check) {
        $a = Ask "2枚目のCD(CP2)が見つかりません。BGMはCP2から鳴ります。`n`nCP2を入れて、読み込みが落ち着いてから「再試行」を押してください。`n「無視」を押すと、BGMなしで起動します。" 'AbortRetryIgnore'
        if ($a -eq 'Abort') { return }
        if ($a -eq 'Ignore') { break }
        $cd = Find-Cp2
    }
    if ($cd) {
        $letter = $cd.Name.Substring(0, 2)
        $first = (Get-Cd | Select-Object -First 1).Name.Substring(0, 2)
        if ($first -ne $letter) {
            $sb = New-Object Text.StringBuilder 500
            [void][DosDev]::QueryDosDevice($letter, $sb, 500); $dev = $sb.ToString()
            $used = [IO.DriveInfo]::GetDrives() | ForEach-Object { $_.Name.Substring(0, 2) }
            $free = 'B:', 'A:' | Where-Object { $used -notcontains $_ } | Select-Object -First 1
            if ($free -and $dev -and [DosDev]::DefineDosDevice(1, $free, $dev)) { $alias = $free }
            else { [void](Ask 'BGM用のドライブを割り当てられませんでした。BGMが鳴らないことがあります。' 'OK') }
        }
    }
    if ($Check) { "CP2=$letter 先頭=$first 別名=$alias 別名で読める=$(if ($alias) { Test-Path "$alias\_SETUP.2" })"; return }
    (Start-Process -FilePath (Join-Path $game 'Comic.exe') -WorkingDirectory $game -PassThru).WaitForExit()
}
catch { [void](Ask "起動できませんでした。`n`n$($_.Exception.Message)" 'OK') }
finally { if ($alias) { [void][DosDev]::DefineDosDevice(7, $alias, $dev) } }
