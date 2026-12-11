# Compila todos los modulos nativos de ZenSuite (cero dependencias externas)
$ErrorActionPreference = "Stop"

$modules = @("launcher", "hud", "glass", "snap", "suite")
foreach ($m in $modules) {
    $script = Join-Path (Join-Path $PSScriptRoot $m) "build.ps1"
    if (Test-Path $script) {
        Write-Host "`n>>> Compilando $m ..." -ForegroundColor Cyan
        & $script
    }
}

Write-Host "`nTodos los modulos de ZenSuite compilados correctamente." -ForegroundColor Green
