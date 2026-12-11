param(
    [int]$ThemeIndex = -1
)

$ErrorActionPreference = "SilentlyContinue"
$themeFile = "C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\hud\hud_theme.txt"
$wtPath = "C:\Users\zeus1\AppData\Local\Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json"

$themeNames = @("Obsidian Minimal", "Zen Aurora", "Zen Sakura Night", "Zen Amber Dusk", "Zen Frosted Glass")

if ($ThemeIndex -lt 0) {
    if (Test-Path $themeFile) {
        $raw = (Get-Content $themeFile -Raw).Trim()
        if ($raw -match '^\d+$') { $ThemeIndex = [int]$raw } else { $ThemeIndex = 0 }
    } else {
        $ThemeIndex = 0
    }
}
$ThemeIndex = (($ThemeIndex % 5) + 5) % 5

# Persist shared theme index
New-Item -ItemType Directory -Path (Split-Path $themeFile) -Force | Out-Null
Set-Content -Path $themeFile -Value $ThemeIndex -NoNewline

if (-not (Test-Path $wtPath)) { exit 0 }

$json = Get-Content $wtPath -Raw | ConvertFrom-Json

$zenSchemes = @(
    @{
        name = "Obsidian Minimal"; background = "#111318"; foreground = "#D8DEE9"; cursorColor = "#89B4FA"; selectionBackground = "#283457"
        black = "#1E222A"; red = "#F7768E"; green = "#9ECE6A"; yellow = "#E0AF68"; blue = "#7AA2F7"; purple = "#BB9AF7"; cyan = "#7DCFFF"; white = "#A9B1D6"
        brightBlack = "#565F89"; brightRed = "#F38BA8"; brightGreen = "#A6E3A1"; brightYellow = "#F9E2AF"; brightBlue = "#89B4FA"; brightPurple = "#CBA6F7"; brightCyan = "#94E2D5"; brightWhite = "#CDD6F4"
    },
    @{
        name = "Zen Aurora"; background = "#0E1A22"; foreground = "#EBF9F7"; cursorColor = "#2DD4BF"; selectionBackground = "#1F394A"
        black = "#152633"; red = "#F87171"; green = "#34D399"; yellow = "#FBBF24"; blue = "#38BDF8"; purple = "#A78BFA"; cyan = "#2DD4BF"; white = "#C8E6E2"
        brightBlack = "#4E707D"; brightRed = "#FCA5A5"; brightGreen = "#6EE7B7"; brightYellow = "#FDE68A"; brightBlue = "#7DD3FC"; brightPurple = "#C4B5FD"; brightCyan = "#5EEAD4"; brightWhite = "#FFFFFF"
    },
    @{
        name = "Zen Sakura Night"; background = "#18101E"; foreground = "#FDF2F8"; cursorColor = "#F472B6"; selectionBackground = "#3B2444"
        black = "#27182D"; red = "#FB7185"; green = "#86EFAC"; yellow = "#FDE047"; blue = "#93C5FD"; purple = "#C084FC"; cyan = "#F9A8D4"; white = "#E9D5E8"
        brightBlack = "#7A5B7E"; brightRed = "#FDA4AF"; brightGreen = "#BBF7D0"; brightYellow = "#FEF08A"; brightBlue = "#BFDBFE"; brightPurple = "#D8B4FE"; brightCyan = "#FBCFE8"; brightWhite = "#FFFFFF"
    },
    @{
        name = "Zen Amber Dusk"; background = "#181310"; foreground = "#FEF6EE"; cursorColor = "#F59E0B"; selectionBackground = "#3B2C22"
        black = "#271D17"; red = "#F87171"; green = "#A3E635"; yellow = "#F59E0B"; blue = "#60A5FA"; purple = "#FB923C"; cyan = "#FBBF24"; white = "#E7D5C6"
        brightBlack = "#7C6454"; brightRed = "#FCA5A5"; brightGreen = "#BEF264"; brightYellow = "#FCD34D"; brightBlue = "#93C5FD"; brightPurple = "#FDBA74"; brightCyan = "#FDE68A"; brightWhite = "#FFFFFF"
    },
    @{
        name = "Zen Frosted Glass"; background = "#F2F6FC"; foreground = "#1A2233"; cursorColor = "#2563EB"; selectionBackground = "#CBDDF7"
        black = "#1A2233"; red = "#DC2626"; green = "#059669"; yellow = "#D97706"; blue = "#2563EB"; purple = "#7C3AED"; cyan = "#0D9488"; white = "#64748B"
        brightBlack = "#475569"; brightRed = "#EF4444"; brightGreen = "#10B981"; brightYellow = "#F59E0B"; brightBlue = "#3B82F6"; brightPurple = "#8B5CF6"; brightCyan = "#14B8A6"; brightWhite = "#0F172A"
    }
)

$existing = @()
if ($json.schemes) {
    $zenNames = $zenSchemes | ForEach-Object { $_.name }
    $existing = @($json.schemes | Where-Object { $zenNames -notcontains $_.name })
}
$json.schemes = @($existing) + @($zenSchemes)

$selectedName = if ($ThemeIndex -eq 4) { "Obsidian Minimal" } else { $themeNames[$ThemeIndex] }
$json.profiles.defaults.colorScheme = $selectedName
$json.theme = "dark"

$json | ConvertTo-Json -Depth 10 | Set-Content -Path $wtPath -Encoding UTF8
Write-Output "SYNCED_THEME: $selectedName"
