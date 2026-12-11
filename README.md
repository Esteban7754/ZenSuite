# ✦ ZenSuite — Suite minimalista nativa para Windows 11

Colección de utilidades **nativas en C# + WPF** (cero dependencias externas, ~150 KB en total) y configuración de **PowerShell + Oh My Posh** para transformar Windows 11 en un entorno limpio, rápido y personalizable.

## Módulos incluidos

| Módulo | Carpeta | Descripción | Atajos |
| :--- | :--- | :--- | :--- |
| **ZenSuite** | `suite/` | Centro de Control unificado: iniciar/detener módulos, arranque automático, sincronización de 5 temas, Auto-Gaming y Mantenimiento 1-clic | Menú Inicio → `ZenSuite` |
| **ZenLaunch** | `launcher/` | Lanzador rápido con iconos reales, búsqueda fuzzy + frecuencia, calculadora (`=`), búsqueda de archivos (`f`), Color Picker (`color`), generador de contraseñas (`pass`), `ip`, `kill <app>`, `> <cmd>`, `g`/`yt` | `Ctrl + Espacio` |
| **ZenHUD** | `hud/` | Widget minimalista de escritorio: reloj, CPU, **GPU NVIDIA (`nvidia-smi` °C/VRAM/gráfico)**, RAM, Disco C:, batería, Focus Pomodoro, tareas rápidas y Modos | Botón `◐` cambia tema · `▴/▾` modo compacto |
| **ZenGlass** | `glass/` | Trío de widgets estilo *Liquid Glass*: píldora superior centrada (música + ecualizador + evento + reloj), Calendario con eventos y reproductor *Now Playing* | Arrastrables · Clic derecho en bandeja |
| **ZenSnap + ZenClip** | `snap/` | Organizador de ventanas (mitades, tercios, maximizar, centrar), *Always on Top*, portapapeles con historial + favoritos y **Auto-Modo Gaming** | `Ctrl + Alt + ←/→/↑/↓` · `Ctrl + Shift + Alt + 1/2/3` · `Ctrl + Alt + T` · `Ctrl + Shift + V` |

## Extras incluidos

- **`zen-pills.omp.json`** + **`powershell/Microsoft.PowerShell_profile.ps1`**: prompt moderno de píldoras redondeadas para **Oh My Posh** + `JetBrainsMono NF`, colores `PSReadLine` y comandos rápidos (`sys`, `ll`, `modo`, `tema`, `mkcd`).
- **`modes.ps1`**: selector de perfiles (`estudio`, `gaming`, `limpio`) que libera apps pesadas y WSL2.
- **`sync-theme.ps1`**: sincroniza los 5 temas (*Obsidian*, *Aurora*, *Sakura Night*, *Amber Dusk*, *Frosted Glass*) entre ZenSuite y Windows Terminal.
- **`maintenance.ps1`**: limpieza rápida en 1 clic (Temp, cachés `pip`/`npm`, Papelera opcional y comprobación de `winget`).

## Compilación rápida (sin instalar SDKs)

Todos los módulos compilan directamente usando el compilador `.NET Framework` (`csc.exe`) incluido de serie en Windows 11:

```powershell
.\build-all.ps1
```

Esto genera los 5 ejecutables nativos (`ZenSuite.exe`, `ZenLaunch.exe`, `ZenHUD.exe`, `ZenGlass.exe`, `ZenSnap.exe`). Luego abre `suite\ZenSuite.exe` para gestionar todo desde el Centro de Control.
