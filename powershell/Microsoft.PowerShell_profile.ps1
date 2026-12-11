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

# --- PSReadLine: colores limpios sobre cristal oscuro + historial inteligente ---
if (Get-Module -ListAvailable -Name PSReadLine) {
    Import-Module PSReadLine -ErrorAction SilentlyContinue
    Set-PSReadLineKeyHandler -Key UpArrow -Function HistorySearchBackward
    Set-PSReadLineKeyHandler -Key DownArrow -Function HistorySearchForward
    Set-PSReadLineKeyHandler -Key Tab -Function MenuComplete
    Set-PSReadLineKeyHandler -Key Ctrl+l -Function ClearScreen

    try {
        Set-PSReadLineOption -Colors @{
            Command   = '#93C5FD'
            Parameter = '#C4B5FD'
            String    = '#6EE7B7'
            Variable  = '#FDBA74'
            Number    = '#FDE68A'
            Operator  = '#5EEAD4'
            Comment   = '#64748B'
            Error     = '#FB7185'
            Keyword   = '#F472B6'
            Type      = '#7DD3FC'
        } -ErrorAction SilentlyContinue
    } catch {}

    try {
        Set-PSReadLineOption -PredictionSource History -ErrorAction Stop
        Set-PSReadLineOption -PredictionViewStyle InlineView -ErrorAction Stop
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

function sys {
    $e = [char]27
    $rst = "$e[0m"; $blue = "$e[38;2;147;197;253m"; $purple = "$e[38;2;196;181;253m"
    $cyan = "$e[38;2;94;234;212m"; $green = "$e[38;2;110;231;183m"; $dim = "$e[38;2;100;116;139m"

    $os = Get-CimInstance Win32_OperatingSystem
    $cpu = (Get-CimInstance Win32_Processor | Select-Object -First 1).Name.Trim()
    $totalRam = [math]::Round($os.TotalVisibleMemorySize / 1MB, 1)
    $usedRam = [math]::Round(($os.TotalVisibleMemorySize - $os.FreePhysicalMemory) / 1MB, 1)
    $uptime = (Get-Date) - $os.LastBootUpTime
    $upStr = "{0}h {1}m" -f [int]$uptime.TotalHours, $uptime.Minutes
    $disk = Get-PSDrive C
    $freeGb = [math]::Round($disk.Free / 1GB, 0)
    $totGb = [math]::Round(($disk.Used + $disk.Free) / 1GB, 0)

    $gpuStr = "N/A"
    if (Get-Command nvidia-smi -ErrorAction SilentlyContinue) {
        $g = (nvidia-smi --query-gpu=name,temperature.gpu,memory.used,memory.total --format=csv,noheader,nounits 2>$null | Select-Object -First 1)
        if ($g) {
            $p = $g -split ','
            if ($p.Count -ge 4) {
                $vUsed = [math]::Round(([double]$p[2].Trim()) / 1024, 1)
                $vTot  = [math]::Round(([double]$p[3].Trim()) / 1024, 1)
                $gpuStr = "{0} · {1}°C · {2} / {3} GB" -f ($p[0].Trim() -replace 'NVIDIA GeForce ',''), $p[1].Trim(), $vUsed, $vTot
            }
        }
    }

    Write-Host ""
    Write-Host ("  ${purple}$($env:USERNAME)${dim}@${blue}$($env:COMPUTERNAME)${rst}")
    Write-Host ("  ${dim}OS      ${rst}$($os.Caption -replace 'Microsoft ','') (Build $($os.BuildNumber))")
    Write-Host ("  ${dim}CPU     ${rst}$cpu")
    Write-Host ("  ${dim}GPU     ${cyan}$gpuStr${rst}")
    Write-Host ("  ${dim}RAM     ${green}$usedRam / $totalRam GB${rst}")
    Write-Host ("  ${dim}Disco   ${rst}$freeGb GB libres de $totGb GB")
    Write-Host ("  ${dim}Uptime  ${rst}$upStr")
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
