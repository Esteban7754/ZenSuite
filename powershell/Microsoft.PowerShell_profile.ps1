# ============================================================
# ZenShell — PowerShell + Oh My Posh (Rounded Pills)
# ============================================================

try {
    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
    $OutputEncoding = [System.Text.Encoding]::UTF8
} catch {}

# --- Oh My Posh (pildoras redondeadas con iconos reales) ---
$ompExe = "$env:LOCALAPPDATA\Microsoft\WindowsApps\oh-my-posh.exe"
$ompTheme = "C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\zen-pills.omp.json"
if ((Test-Path $ompExe) -and (Test-Path $ompTheme)) {
    & $ompExe init pwsh --config $ompTheme | Invoke-Expression
}

# --- PSReadLine: autocompletado predictivo + colores + historial inteligente ---
if (Get-Module -ListAvailable -Name PSReadLine) {
    Import-Module PSReadLine -ErrorAction SilentlyContinue
    Set-PSReadLineKeyHandler -Key UpArrow -Function HistorySearchBackward
    Set-PSReadLineKeyHandler -Key DownArrow -Function HistorySearchForward
    Set-PSReadLineKeyHandler -Key Tab -Function MenuComplete
    Set-PSReadLineKeyHandler -Key Ctrl+l -Function ClearScreen
    Set-PSReadLineKeyHandler -Key F2 -Function SwitchPredictionView

    try {
        Set-PSReadLineOption -Colors @{
            Command             = '#93C5FD'
            Parameter           = '#C4B5FD'
            String              = '#6EE7B7'
            Variable            = '#FDBA74'
            Number              = '#FDE68A'
            Operator            = '#5EEAD4'
            Comment             = '#64748B'
            Error               = '#FB7185'
            Keyword             = '#F472B6'
            Type                = '#7DD3FC'
            InlinePrediction    = '#475569'
            ListPrediction      = '#93C5FD'
            ListPredictionSelected = '#1E293B'
        } -ErrorAction SilentlyContinue
    } catch {}

    try {
        Set-PSReadLineOption -PredictionSource History -ErrorAction Stop
        Set-PSReadLineOption -PredictionViewStyle InlineView -ErrorAction Stop
        Set-PSReadLineOption -HistoryNoDuplicates -MaximumHistoryCount 4096 -ErrorAction SilentlyContinue
    } catch {}
}

# --- Utilidades rapidas ---
function .. { Set-Location .. }
function ... { Set-Location ..\.. }

function mkcd {
    param([Parameter(Mandatory)][string]$Name)
    New-Item -ItemType Directory -Path $Name -Force | Out-Null
    Set-Location $Name
}

function ll {
    param([string]$Path = ".")
    $e = [char]27
    $rst = "$e[0m"; $blue = "$e[38;2;147;197;253m"; $green = "$e[38;2;110;231;183m"
    $purple = "$e[38;2;196;181;253m"; $dim = "$e[38;2;100;116;139m"; $white = "$e[38;2;226;232;240m"

    $items = Get-ChildItem -Path $Path -Force -ErrorAction SilentlyContinue | Sort-Object @{E={$_.PSIsContainer};Descending=$true}, Name
    Write-Host ""
    foreach ($it in $items) {
        $mod = $it.LastWriteTime.ToString("dd MMM HH:mm")
        if ($it.PSIsContainer) {
            Write-Host ("  ${dim}{0,-13} {1,8}${rst}  ${blue}{2}/${rst}" -f $mod, "<DIR>", $it.Name)
        } else {
            $sz = if ($it.Length -ge 1MB) { "{0:0.1} MB" -f ($it.Length / 1MB) }
                  elseif ($it.Length -ge 1KB) { "{0:0.0} KB" -f ($it.Length / 1KB) }
                  else { "{0} B" -f $it.Length }
            $ext = $it.Extension.ToLower()
            $col = switch -Regex ($ext) {
                '\.(exe|bat|cmd|msi)$' { $green }
                '\.(ps1|py|js|ts|cs|json|html|css)$' { $purple }
                default { $white }
            }
            Write-Host ("  ${dim}{0,-13} {1,8}${rst}  ${col}{2}${rst}" -f $mod, $sz, $it.Name)
        }
    }
    Write-Host ""
}

function Format-ZenBar {
    param([double]$Percent, [string]$Color)
    $e = [char]27; $rst = "$e[0m"; $dim = "$e[38;2;51;65;85m"
    $pct = [math]::Max(0, [math]::Min(100, $Percent))
    $filled = [int][math]::Round($pct / 10.0)
    $empty = 10 - $filled
    return "${Color}" + ("█" * $filled) + "${dim}" + ("░" * $empty) + "${rst}"
}

function sys {
    $e = [char]27
    $rst = "$e[0m"; $blue = "$e[38;2;147;197;253m"; $purple = "$e[38;2;196;181;253m"
    $cyan = "$e[38;2;94;234;212m"; $green = "$e[38;2;110;231;183m"; $amber = "$e[38;2;253;230;138m"
    $pink = "$e[38;2;244;114;182m"; $red = "$e[38;2;251;113;133m"; $dim = "$e[38;2;100;116;139m"
    $bold = "$e[1m"

    $os = Get-CimInstance Win32_OperatingSystem
    $cpuObj = Get-CimInstance Win32_Processor | Select-Object -First 1
    $cpuName = $cpuObj.Name.Trim() -replace '\s+with Radeon Graphics',''
    $cpuLoad = if ($null -ne $cpuObj.LoadPercentage) { [double]$cpuObj.LoadPercentage } else { 0 }

    $totalRam = [math]::Round($os.TotalVisibleMemorySize / 1MB, 1)
    $usedRam = [math]::Round(($os.TotalVisibleMemorySize - $os.FreePhysicalMemory) / 1MB, 1)
    $ramPct = [math]::Round(($usedRam / $totalRam) * 100, 0)

    $uptime = (Get-Date) - $os.LastBootUpTime
    $upStr = "{0}h {1}m" -f [int]$uptime.TotalHours, $uptime.Minutes

    $disk = Get-PSDrive C
    $freeGb = [math]::Round($disk.Free / 1GB, 0)
    $totGb = [math]::Round(($disk.Used + $disk.Free) / 1GB, 0)
    $diskPct = [math]::Round((($totGb - $freeGb) / $totGb) * 100, 0)

    # GPU full telemetry via nvidia-smi (including P-State)
    $gpuStr = "N/A"; $gpuBar = ""
    if (Get-Command nvidia-smi -ErrorAction SilentlyContinue) {
        $g = (nvidia-smi --query-gpu=name,utilization.gpu,temperature.gpu,memory.used,memory.total,power.draw,clocks.gr,pstate --format=csv,noheader,nounits 2>$null | Select-Object -First 1)
        if ($g) {
            $p = $g -split ','
            if ($p.Count -ge 8) {
                $gName = $p[0].Trim() -replace 'NVIDIA GeForce ',''
                $gUtil = [double]$p[1].Trim()
                $gTemp = $p[2].Trim()
                $vUsed = [math]::Round(([double]$p[3].Trim()) / 1024, 1)
                $vTot  = [math]::Round(([double]$p[4].Trim()) / 1024, 1)
                $gWatt = [math]::Round([double]$p[5].Trim(), 0)
                $gClk  = $p[6].Trim()
                $gPst  = $p[7].Trim()
                $gpuBar = Format-ZenBar $gUtil $cyan
                $gpuStr = "${gName} · ${gUtil}% · ${gTemp}°C · ${gWatt}W · ${gClk}MHz (${gPst}) · ${vUsed}/${vTot} GB"
            }
        }
    }

    # Geek stats: Power plan, WSL2, TCP listening ports, Top 3 RAM hogs
    $planRaw = (powercfg /getactivescheme 2>$null)
    $planName = if ($planRaw -match '\((.+)\)') { $Matches[1] } else { "Normal" }
    $wslState = if (Get-Process -Name "vmmemWSL" -ErrorAction SilentlyContinue) { "${amber}WSL2 ON${rst}" } else { "${green}WSL2 OFF${rst}" }
    $listenCount = 0
    try { $listenCount = (Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue).Count } catch {}

    $topProcs = (Get-Process | Group-Object ProcessName | ForEach-Object {
        [PSCustomObject]@{
            Name = $_.Name
            MB   = [math]::Round((($_.Group | Measure-Object WorkingSet64 -Sum).Sum / 1MB), 0)
        }
    } | Sort-Object MB -Descending | Select-Object -First 3 | ForEach-Object {
        "$($_.Name) ($($_.MB) MB)"
    }) -join " · "

    # Last 5 commands from persistent PSReadLine history
    $histPath = (Get-PSReadLineOption -ErrorAction SilentlyContinue).HistorySavePath
    $recentCmds = @()
    if ($histPath -and (Test-Path $histPath)) {
        $recentCmds = Get-Content $histPath -Tail 12 -ErrorAction SilentlyContinue | Where-Object { $_.Trim() -ne "" -and $_.Trim() -ne "sys" } | Select-Object -Unique | Select-Object -Last 5
    }

    # Network IP + Ping to 1.1.1.1
    $localIp = (Get-NetIPAddress -AddressFamily IPv4 -InterfaceAlias "Ethernet*" -ErrorAction SilentlyContinue | Select-Object -First 1).IPAddress
    if (-not $localIp) { $localIp = "N/A" }
    $pingMs = "N/A"
    try {
        $ping = (New-Object System.Net.NetworkInformation.Ping).Send("1.1.1.1", 600)
        if ($ping.Status -eq "Success") { $pingMs = "$($ping.RoundtripTime) ms" }
    } catch {}

    # Study hours from ZenGlass
    $studyStr = "0h 00m hoy · 0h 00m semana"
    $studyFile = "C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\glass\study_log.txt"
    if (Test-Path $studyFile) {
        $map = @{}
        Get-Content $studyFile | ForEach-Object {
            $sp = $_ -split '\|'
            if ($sp.Count -ge 2) { $map[$sp[0]] = [int]$sp[1] }
        }
        $todayKey = (Get-Date).ToString("yyyy-MM-dd")
        $tSec = if ($map.ContainsKey($todayKey)) { $map[$todayKey] } else { 0 }
        $wSec = 0
        for ($i = 0; $i -lt 7; $i++) {
            $k = (Get-Date).AddDays(-$i).ToString("yyyy-MM-dd")
            if ($map.ContainsKey($k)) { $wSec += $map[$k] }
        }
        $studyStr = "{0}h {1:00}m hoy · {2}h {3:00}m semana" -f [int][math]::Floor($tSec/3600), [int][math]::Floor(($tSec%3600)/60), [int][math]::Floor($wSec/3600), [int][math]::Floor(($wSec%3600)/60)
    }

    $procCount = (Get-Process).Count
    $cores = "$($cpuObj.NumberOfCores)C/$($cpuObj.NumberOfLogicalProcessors)T"
    $cpuBar  = Format-ZenBar $cpuLoad $blue
    $ramBar  = Format-ZenBar $ramPct $purple
    $diskBar = Format-ZenBar $diskPct $green

    Write-Host ""
    Write-Host ("  ${purple}${bold}$($env:USERNAME)${dim}@${blue}${bold}$($env:COMPUTERNAME)${rst}  ${dim}·  $($os.Caption -replace 'Microsoft ','') (Build $($os.BuildNumber))  ·  $planName${rst}")
    Write-Host ("  ${dim}─────────────────────────────────────────────────────────────────────────${rst}")
    Write-Host ("  ${dim}CPU      ${rst}$cpuBar  ${blue}$cpuLoad%${rst}  ${dim}$cpuName ($cores)${rst}")
    Write-Host ("  ${dim}GPU      ${rst}$gpuBar  ${cyan}$gpuStr${rst}")
    Write-Host ("  ${dim}RAM      ${rst}$ramBar  ${purple}$ramPct%${rst}  $usedRam / $totalRam GB ${dim}(DDR4 3000 MHz)${rst}")
    Write-Host ("  ${dim}Disco C  ${rst}$diskBar  ${green}$diskPct%${rst}  $freeGb GB libres de $totGb GB ${dim}(NVMe SSD)${rst}")
    Write-Host ("  ${dim}Red      ${rst}$localIp  ${dim}·${rst}  ping 1.1.1.1: ${amber}$pingMs${rst}  ${dim}·${rst}  $listenCount puertos TCP  ${dim}·${rst}  $wslState")
    Write-Host ("  ${dim}Top RAM  ${rst}${pink}$topProcs${rst}  ${dim}($procCount procs)${rst}")
    Write-Host ("  ${dim}Uptime   ${rst}$upStr  ${dim}·${rst}  Estudio: ${green}$studyStr${rst}")
    if ($recentCmds.Count -gt 0) {
        Write-Host ("  ${dim}Últimos  ${rst}${dim}" + ($recentCmds -join "  │  ") + "${rst}")
    }
    Write-Host ("  ${dim}Paleta   ${rst}${blue}● ${cyan}● ${green}● ${amber}● ${pink}● ${purple}● ${red}●${rst}   ${dim}(F2: lista autocompletar · hist: historial)${rst}")
    Write-Host ""
}

function hist {
    param([string]$Filtro = "", [int]$Cantidad = 15)
    $e = [char]27; $rst = "$e[0m"; $blue = "$e[38;2;147;197;253m"; $dim = "$e[38;2;100;116;139m"; $white = "$e[38;2;226;232;240m"
    $histPath = (Get-PSReadLineOption -ErrorAction SilentlyContinue).HistorySavePath
    if (-not $histPath -or -not (Test-Path $histPath)) {
        Write-Host "  Sin historial guardado todavía." -ForegroundColor DarkGray
        return
    }
    $lines = Get-Content $histPath -ErrorAction SilentlyContinue | Where-Object { $_.Trim() -ne "" }
    if ($Filtro) { $lines = $lines | Where-Object { $_ -like "*$Filtro*" } }
    $recent = $lines | Select-Object -Last $Cantidad
    Write-Host ""
    Write-Host ("  ${blue}Últimos comandos${rst}" + $(if($Filtro){" ${dim}(filtro: $Filtro)${rst}"}else{""}))
    Write-Host ("  ${dim}──────────────────────────────────────────────${rst}")
    $idx = 1
    foreach ($l in $recent) {
        Write-Host ("  ${dim}{0,2}.${rst}  ${white}{1}${rst}" -f $idx, $l)
        $idx++
    }
    Write-Host ""
}
Set-Alias -Name h -Value hist -ErrorAction SilentlyContinue

function estudio {
    $e = [char]27
    $rst = "$e[0m"; $green = "$e[38;2;110;231;183m"; $blue = "$e[38;2;147;197;253m"
    $purple = "$e[38;2;196;181;253m"; $dim = "$e[38;2;100;116;139m"; $bold = "$e[1m"

    $studyFile = "C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\glass\study_log.txt"
    $map = @{}
    if (Test-Path $studyFile) {
        Get-Content $studyFile | ForEach-Object {
            $sp = $_ -split '\|'
            if ($sp.Count -ge 2) { $map[$sp[0]] = [int]$sp[1] }
        }
    }

    $wSec = 0; $mSec = 0; $maxDay = 3600
    for ($i = 0; $i -lt 30; $i++) {
        $k = (Get-Date).AddDays(-$i).ToString("yyyy-MM-dd")
        $s = if ($map.ContainsKey($k)) { $map[$k] } else { 0 }
        $mSec += $s
        if ($i -lt 7) {
            $wSec += $s
            if ($s -gt $maxDay) { $maxDay = $s }
        }
    }

    Write-Host ""
    Write-Host ("  ${green}${bold}Estadisticas de Estudio (ZenGlass)${rst}  ${dim}·  Semana: {0}h {1:00}m  ·  Mes: {2}h {3:00}m${rst}" -f [int][math]::Floor($wSec/3600), [int][math]::Floor(($wSec%3600)/60), [int][math]::Floor($mSec/3600), [int][math]::Floor(($mSec%3600)/60))
    Write-Host ("  ${dim}───────────────────────────────────────────────────────${rst}")
    for ($i = 6; $i -ge 0; $i--) {
        $d = (Get-Date).AddDays(-$i)
        $k = $d.ToString("yyyy-MM-dd")
        $s = if ($map.ContainsKey($k)) { $map[$k] } else { 0 }
        $pct = [math]::Min(100, ($s / $maxDay) * 100)
        $bar = Format-ZenBar $pct $green
        $dayLbl = $d.ToString("ddd dd")
        $tFmt = "{0}h {1:00}m" -f [int][math]::Floor($s/3600), [int][math]::Floor(($s%3600)/60)
        $hi = if ($i -eq 0) { $blue } else { $dim }
        Write-Host ("  ${hi}{0,-8}${rst} $bar  ${purple}{1}${rst}" -f $dayLbl, $tFmt)
    }
    Write-Host ""
}

function modo {
    param([string]$Nombre)
    $script = "C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\modes.ps1"
    if (Test-Path $script) {
        if ($Nombre) { & $script -Modo $Nombre } else { & $script }
    }
}

function tema {
    param([int]$Indice = -1)
    $sync = "C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\sync-theme.ps1"
    $themeFile = "C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\hud\hud_theme.txt"
    if ($Indice -lt 0) {
        $cur = 0
        if (Test-Path $themeFile) { [void][int]::TryParse((Get-Content $themeFile -Raw).Trim(), [ref]$cur) }
        $Indice = ($cur + 1) % 5
    }
    if (Test-Path $sync) { & $sync -ThemeIndex $Indice }
}
