# Mantenimiento rapido en 1 clic de ZenSuite
Write-Host ""
Write-Host "=== ZenSuite — Mantenimiento Rapido ===" -ForegroundColor Cyan

$freeBefore = (Get-PSDrive C).Free

# 1. Limpiar Temp de usuario
Write-Host "[1/4] Limpiando temporales de Windows..." -ForegroundColor DarkCyan
Get-ChildItem -Path $env:TEMP -Force -ErrorAction SilentlyContinue | ForEach-Object {
    Remove-Item -Path $_.FullName -Recurse -Force -ErrorAction SilentlyContinue
}

# 2. Limpiar caches pip / npm
Write-Host "[2/4] Limpiando caches de desarrollo (pip / npm)..." -ForegroundColor DarkCyan
foreach ($c in @("$env:LOCALAPPDATA\pip\Cache", "$env:LOCALAPPDATA\npm-cache")) {
    if (Test-Path $c) {
        Get-ChildItem -Path $c -Force -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# 3. Vaciar Papelera (opcional con confirmacion)
$vaciar = Read-Host "[3/4] ¿Vaciar la Papelera de reciclaje? (s/N)"
if ($vaciar -match "^[sS]") {
    Clear-RecycleBin -Force -ErrorAction SilentlyContinue
    Write-Host "  [+] Papelera vaciada." -ForegroundColor Green
}

# 4. Comprobar actualizaciones en winget
Write-Host "[4/4] Comprobando actualizaciones disponibles en winget..." -ForegroundColor DarkCyan
winget upgrade --accept-source-agreements

$freeAfter = (Get-PSDrive C).Free
$freedMb = [math]::Round(($freeAfter - $freeBefore) / 1MB, 1)
$freeNowGb = [math]::Round($freeAfter / 1GB, 1)
Write-Host ""
Write-Host "Listo! Espacio recuperado: $freedMb MB | Libre en C: $freeNowGb GB" -ForegroundColor Green
Write-Host ""
