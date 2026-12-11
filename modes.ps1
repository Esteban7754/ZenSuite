param(
    [ValidateSet("estudio", "gaming", "limpio", "")]
    [string]$Modo = ""
)

function Stop-AppsQuietly {
    param([string[]]$Names)
    foreach ($n in $Names) {
        $procs = Get-Process -Name $n -ErrorAction SilentlyContinue
        if ($procs) {
            $procs | Stop-Process -Force -ErrorAction SilentlyContinue
            Write-Host "  [-] Cerrado: $n" -ForegroundColor DarkGray
        }
    }
}

if (-not $Modo) {
    Write-Host ""
    Write-Host "=== Selector de Modos de Windows ===" -ForegroundColor Cyan
    Write-Host "  1) estudio  - Cierra apps de gaming/distracciones para concentrarte"
    Write-Host "  2) gaming   - Cierra Docker/Ollama para liberar RAM y abre Steam/Discord"
    Write-Host "  3) limpio   - Cierra todas las apps pesadas en segundo plano"
    Write-Host ""
    $choice = Read-Host "Elige un modo (1/2/3 o nombre)"
    switch ($choice.ToLower()) {
        "1"       { $Modo = "estudio" }
        "estudio" { $Modo = "estudio" }
        "2"       { $Modo = "gaming" }
        "gaming"  { $Modo = "gaming" }
        "3"       { $Modo = "limpio" }
        "limpio"  { $Modo = "limpio" }
        default   { Write-Host "Cancelado." -ForegroundColor Yellow; exit 0 }
    }
}

switch ($Modo) {
    "estudio" {
        Write-Host "`nActivando MODO ESTUDIO..." -ForegroundColor Green
        Stop-AppsQuietly @("steam", "steamwebhelper", "RiotClientServices", "RiotClientUx", "Blitz", "Discord")
        Write-Host "  [+] Entorno listo para estudiar o programar." -ForegroundColor Green
    }
    "gaming" {
        Write-Host "`nActivando MODO GAMING..." -ForegroundColor Magenta
        Stop-AppsQuietly @("Docker Desktop", "com.docker.backend", "ollama", "ollama app", "OneDrive", "OneDrive.Sync.Service")
        wsl --shutdown 2>$null
        $steam = "C:\Program Files (x86)\Steam\steam.exe"
        if ((Test-Path $steam) -and -not (Get-Process -Name "steam" -ErrorAction SilentlyContinue)) {
            Start-Process $steam
            Write-Host "  [+] Abriendo Steam" -ForegroundColor Magenta
        }
        $discord = "C:\Users\zeus1\AppData\Local\Discord\Update.exe"
        if ((Test-Path $discord) -and -not (Get-Process -Name "Discord" -ErrorAction SilentlyContinue)) {
            Start-Process $discord -ArgumentList "--processStart Discord.exe"
            Write-Host "  [+] Abriendo Discord" -ForegroundColor Magenta
        }
        Write-Host "  [+] Listo para jugar." -ForegroundColor Magenta
    }
    "limpio" {
        Write-Host "`nActivando MODO LIMPIO (maxima fluidez)..." -ForegroundColor Cyan
        Stop-AppsQuietly @("Docker Desktop", "com.docker.backend", "ollama", "ollama app", "steam", "steamwebhelper", "RiotClientServices", "RiotClientUx", "Blitz", "Discord", "OneDrive", "OneDrive.Sync.Service")
        wsl --shutdown 2>$null
        Write-Host "  [+] RAM y CPU liberadas." -ForegroundColor Cyan
    }
}
