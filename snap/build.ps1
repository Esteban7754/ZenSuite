$ErrorActionPreference = "Stop"

$src = Join-Path $PSScriptRoot "ZenSnap.cs"
$out = Join-Path $PSScriptRoot "ZenSnap.exe"
$fw  = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpf = Join-Path $fw "WPF"
$csc = Join-Path $fw "csc.exe"

Get-Process -Name "ZenSnap" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

Write-Host "Compilando ZenSnap.exe ..." -ForegroundColor Cyan

& $csc /nologo /target:winexe /optimize+ /out:$out `
    /r:"$wpf\PresentationCore.dll" `
    /r:"$wpf\PresentationFramework.dll" `
    /r:"$wpf\WindowsBase.dll" `
    /r:"$fw\System.Xaml.dll" `
    /r:"$fw\System.Windows.Forms.dll" `
    /r:"$fw\System.Drawing.dll" `
    /r:"$fw\System.Core.dll" `
    $src

if ($LASTEXITCODE -eq 0 -and (Test-Path $out)) {
    $sizeKb = [math]::Round((Get-Item $out).Length / 1KB, 1)
    Write-Host "Compilacion exitosa: $out ($sizeKb KB)" -ForegroundColor Green
} else {
    Write-Error "Error al compilar ZenSnap."
}
