using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using MediaColor = System.Windows.Media.Color;
using MediaBrush = System.Windows.Media.SolidColorBrush;
using IOPath = System.IO.Path;

namespace ZenSuite
{
    public class ModuleDef
    {
        public string Name;
        public string ProcessName;
        public string Description;
        public string ExePath;
        public string StartupArgs;
        public TextBlock StatusDot;
        public Button ToggleBtn;
        public CheckBox AutoCheck;
    }

    public class SuiteWindow : Window
    {
        private readonly string _rootDir = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning";
        private readonly string _themeFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\hud\hud_theme.txt";
        private readonly string _syncScript = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\sync-theme.ps1";
        private readonly string _modesScript = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\modes.ps1";
        private readonly string _maintScript = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\maintenance.ps1";
        private readonly string _restoreScript = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\restore.ps1";
        private readonly string _autoGameFlag = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\autogaming.flag";
        private readonly string _startupDir = Environment.GetFolderPath(Environment.SpecialFolder.Startup);

        private readonly string[] _themeNames = new string[] { "Obsidian", "Aurora", "Sakura Night", "Amber Dusk", "Frosted Glass" };
        private int _themeIndex = 0;
        private List<ModuleDef> _modules = new List<ModuleDef>();
        private TextBlock _footerStatus;
        private DispatcherTimer _pollTimer;

        public SuiteWindow()
        {
            Title = "ZenSuite — Centro de Control";
            Width = 540;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            InitModules();
            _themeIndex = ReadTheme();
            BuildUi();
            RefreshModuleStates();

            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };

            _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _pollTimer.Tick += delegate { RefreshModuleStates(); };
            _pollTimer.Start();
        }

        private void InitModules()
        {
            _modules = new List<ModuleDef>
            {
                new ModuleDef
                {
                    Name = "ZenLaunch", ProcessName = "ZenLaunch",
                    Description = "Lanzador rapido (Ctrl+Espacio): apps, calc, color, pass, kill",
                    ExePath = IOPath.Combine(_rootDir, @"launcher\ZenLaunch.exe"),
                    StartupArgs = "--silent"
                },
                new ModuleDef
                {
                    Name = "ZenHUD", ProcessName = "ZenHUD",
                    Description = "Widget escritorio: reloj, RTX 5050, CPU/RAM, Focus, Tareas",
                    ExePath = IOPath.Combine(_rootDir, @"hud\ZenHUD.exe"),
                    StartupArgs = ""
                },
                new ModuleDef
                {
                    Name = "ZenSnap", ProcessName = "ZenSnap",
                    Description = "Ventanas (Ctrl+Alt+Flechas), Always on Top (T), ZenClip (Ctrl+Shift+V)",
                    ExePath = IOPath.Combine(_rootDir, @"snap\ZenSnap.exe"),
                    StartupArgs = ""
                },
                new ModuleDef
                {
                    Name = "ZenGlass", ProcessName = "ZenGlass",
                    Description = "Widgets Liquid Glass: Pildora superior, Calendario y Now Playing",
                    ExePath = IOPath.Combine(_rootDir, @"glass\ZenGlass.exe"),
                    StartupArgs = ""
                }
            };
        }

        private static MediaColor ColorFromHex(string hex)
        {
            return (MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        }

        private static MediaBrush BrushFromHex(string hex)
        {
            return new MediaBrush(ColorFromHex(hex));
        }

        private int ReadTheme()
        {
            try
            {
                if (File.Exists(_themeFile))
                {
                    int idx;
                    if (int.TryParse(File.ReadAllText(_themeFile).Trim(), out idx) && idx >= 0 && idx < 5) return idx;
                }
            }
            catch { }
            return 0;
        }

        private void GetTheme(out string bg, out string sec, out string border, out string text, out string muted, out string accent1, out string accent2, out string btnBg)
        {
            switch (_themeIndex)
            {
                case 1: bg = "#F20F1E28"; sec = "#55182B3A"; border = "#2B4F5C"; text = "#EBF9F7"; muted = "#84AAB3"; accent1 = "#2DD4BF"; accent2 = "#A78BFA"; btnBg = "#152633"; break;
                case 2: bg = "#F2211524"; sec = "#55301E36"; border = "#56335A"; text = "#FDF2F8"; muted = "#B695B8"; accent1 = "#F472B6"; accent2 = "#C084FC"; btnBg = "#27182D"; break;
                case 3: bg = "#F2221A15"; sec = "#5533261D"; border = "#5B412D"; text = "#FEF6EE"; muted = "#B8A08E"; accent1 = "#F59E0B"; accent2 = "#FB923C"; btnBg = "#271D17"; break;
                case 4: bg = "#F4F4F7FC"; sec = "#88FFFFFF"; border = "#C2CFE0"; text = "#1A2233"; muted = "#5B6880"; accent1 = "#2563EB"; accent2 = "#0D9488"; btnBg = "#E6EEF9"; break;
                default: bg = "#F2141822"; sec = "#551C2232"; border = "#33415C"; text = "#EDF2F7"; muted = "#8A95AC"; accent1 = "#89B4FA"; accent2 = "#CBA6F7"; btnBg = "#1A2030"; break;
            }
        }

        private void BuildUi()
        {
            string bg, sec, border, text, muted, accent1, accent2, btnBg;
            GetTheme(out bg, out sec, out border, out text, out muted, out accent1, out accent2, out btnBg);

            var card = new Border
            {
                Margin = new Thickness(16),
                Background = BrushFromHex(bg),
                BorderBrush = BrushFromHex(border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(18),
                ClipToBounds = true,
                Effect = new DropShadowEffect { Color = MediaColor.FromRgb(0, 0, 0), BlurRadius = 26, ShadowDepth = 6, Opacity = 0.45 }
            };

            var outer = new StackPanel();
            outer.Children.Add(new Border
            {
                Height = 3,
                Background = new LinearGradientBrush(ColorFromHex(accent1), ColorFromHex(accent2), 0)
            });

            var body = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };

            // Header
            var head = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel();
            titleStack.Children.Add(new TextBlock
            {
                Text = "✦ ZenSuite",
                Foreground = BrushFromHex(text),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 20,
                FontWeight = FontWeights.Bold
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = "Centro de Control de tu Windows personalizado",
                Foreground = BrushFromHex(muted),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 11.5
            });
            Grid.SetColumn(titleStack, 0);
            head.Children.Add(titleStack);

            var headBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            var startAllBtn = MakeBtn("Iniciar todo", accent1, text, btnBg);
            startAllBtn.Click += delegate { StartAllModules(); };
            var closeBtn = MakeBtn("✕", "#F38BA8", text, btnBg);
            closeBtn.Margin = new Thickness(6, 0, 0, 0);
            closeBtn.Click += delegate { Application.Current.Shutdown(); };
            headBtns.Children.Add(startAllBtn);
            headBtns.Children.Add(closeBtn);
            Grid.SetColumn(headBtns, 1);
            head.Children.Add(headBtns);
            body.Children.Add(head);

            // Section 1: Modules
            var modCard = MakeSection(sec, border);
            var modStack = new StackPanel();
            modStack.Children.Add(MakeSectionTitle("MÓDULOS", muted));

            foreach (var m in _modules)
            {
                var captured = m;
                var row = new Grid { Margin = new Thickness(0, 5, 0, 5) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                captured.StatusDot = new TextBlock
                {
                    Text = "●",
                    Foreground = BrushFromHex(muted),
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(captured.StatusDot, 0);

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock { Text = captured.Name, Foreground = BrushFromHex(text), FontSize = 13, FontWeight = FontWeights.SemiBold });
                info.Children.Add(new TextBlock { Text = captured.Description, Foreground = BrushFromHex(muted), FontSize = 10.5, TextTrimming = TextTrimming.CharacterEllipsis });
                Grid.SetColumn(info, 1);

                captured.AutoCheck = new CheckBox
                {
                    Content = "Auto",
                    Foreground = BrushFromHex(muted),
                    FontSize = 10.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 8, 0),
                    IsChecked = File.Exists(IOPath.Combine(_startupDir, captured.Name + ".lnk"))
                };
                captured.AutoCheck.Click += delegate { SetModuleAutoStart(captured, captured.AutoCheck.IsChecked == true); };
                Grid.SetColumn(captured.AutoCheck, 2);

                captured.ToggleBtn = MakeBtn("Iniciar", accent1, text, btnBg);
                captured.ToggleBtn.Width = 72;
                captured.ToggleBtn.Click += delegate { ToggleModule(captured); };
                Grid.SetColumn(captured.ToggleBtn, 3);

                row.Children.Add(captured.StatusDot);
                row.Children.Add(info);
                row.Children.Add(captured.AutoCheck);
                row.Children.Add(captured.ToggleBtn);
                modStack.Children.Add(row);
            }
            modCard.Child = modStack;
            body.Children.Add(modCard);

            // Section 2: Global Theme Sync
            var themeCard = MakeSection(sec, border);
            themeCard.Margin = new Thickness(0, 10, 0, 0);
            var themeStack = new StackPanel();
            themeStack.Children.Add(MakeSectionTitle("TEMA SINCRONIZADO (ZEN + WINDOWS TERMINAL)", muted));

            var themeRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            for (int i = 0; i < _themeNames.Length; i++)
            {
                int idx = i;
                var tb = MakeBtn(_themeNames[i], (idx == _themeIndex) ? accent1 : border, text, btnBg);
                tb.Margin = new Thickness(0, 0, 6, 4);
                if (idx == _themeIndex) tb.BorderBrush = BrushFromHex(accent1);
                tb.Click += delegate { ApplyGlobalTheme(idx); };
                themeRow.Children.Add(tb);
            }
            themeStack.Children.Add(themeRow);

            var wallStyleLabel = MakeSectionTitle("FONDO ANIMADO Y MANTENIMIENTO", muted);
            wallStyleLabel.Margin = new Thickness(0, 8, 0, 4);
            themeStack.Children.Add(wallStyleLabel);

            var quickToolsRow = new WrapPanel();
            var bLively = MakeBtn("Abrir Lively Wallpaper", accent2, text, btnBg);
            bLively.Margin = new Thickness(0, 0, 6, 4);
            bLively.Click += delegate { StartSafe("shell:AppsFolder\\12030rocksdanister.LivelyWallpaper_97hta09mmv6hy!App", ""); SetStatus("Abriendo Lively Wallpaper..."); };

            var bMaint = MakeBtn("Mantenimiento 1-clic", "#A6E3A1", text, btnBg);
            bMaint.Margin = new Thickness(0, 0, 6, 4);
            bMaint.Click += delegate { StartSafe("wt.exe", "powershell.exe -NoExit -ExecutionPolicy Bypass -File \"" + _maintScript + "\""); SetStatus("Ejecutando mantenimiento rápido..."); };

            var bDev = MakeBtn("Abrir C:\\Dev", accent1, text, btnBg);
            bDev.Margin = new Thickness(0, 0, 6, 4);
            bDev.Click += delegate { StartSafe("explorer.exe", @"C:\Dev"); };

            quickToolsRow.Children.Add(bLively);
            quickToolsRow.Children.Add(bMaint);
            quickToolsRow.Children.Add(bDev);
            themeStack.Children.Add(quickToolsRow);

            themeCard.Child = themeStack;
            body.Children.Add(themeCard);

            // Section 3: Auto-Gaming & Modes
            var autoCard = MakeSection(sec, border);
            autoCard.Margin = new Thickness(0, 10, 0, 0);
            var autoStack = new StackPanel();
            autoStack.Children.Add(MakeSectionTitle("AUTOMATIZACIÓN Y MODOS", muted));

            var autoGameChk = new CheckBox
            {
                Content = "Auto-Modo Gaming (libera Docker/Ollama y sube energía al detectar juegos)",
                Foreground = BrushFromHex(text),
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 8),
                IsChecked = File.Exists(_autoGameFlag)
            };
            autoGameChk.Click += delegate
            {
                try
                {
                    if (autoGameChk.IsChecked == true) File.WriteAllText(_autoGameFlag, "on");
                    else if (File.Exists(_autoGameFlag)) File.Delete(_autoGameFlag);
                    SetStatus(autoGameChk.IsChecked == true ? "Auto-Modo Gaming activado (requiere ZenSnap activo)" : "Auto-Modo Gaming desactivado");
                }
                catch { }
            };
            autoStack.Children.Add(autoGameChk);

            var modesRow = new StackPanel { Orientation = Orientation.Horizontal };
            var bEst = MakeBtn("Modo Estudio", "#A6E3A1", text, btnBg);
            bEst.Click += delegate { RunMode("estudio"); };
            var bGam = MakeBtn("Modo Gaming", accent2, text, btnBg);
            bGam.Margin = new Thickness(6, 0, 0, 0);
            bGam.Click += delegate { RunMode("gaming"); };
            var bLim = MakeBtn("Modo Limpio", accent1, text, btnBg);
            bLim.Margin = new Thickness(6, 0, 0, 0);
            bLim.Click += delegate { RunMode("limpio"); };
            var bEdit = MakeBtn("Editar Modos", muted, text, btnBg);
            bEdit.Margin = new Thickness(6, 0, 0, 0);
            bEdit.Click += delegate { StartSafe("notepad.exe", _modesScript); };
            var bRestore = MakeBtn("Restaurar", "#F38BA8", text, btnBg);
            bRestore.Margin = new Thickness(6, 0, 0, 0);
            bRestore.Click += delegate { StartSafe("powershell.exe", "-NoExit -ExecutionPolicy Bypass -File \"" + _restoreScript + "\""); };

            modesRow.Children.Add(bEst);
            modesRow.Children.Add(bGam);
            modesRow.Children.Add(bLim);
            modesRow.Children.Add(bEdit);
            modesRow.Children.Add(bRestore);
            autoStack.Children.Add(modesRow);
            autoCard.Child = autoStack;
            body.Children.Add(autoCard);

            _footerStatus = new TextBlock
            {
                Text = "Listo · Todos tus módulos en " + _rootDir,
                Foreground = BrushFromHex(muted),
                FontSize = 10.5,
                Margin = new Thickness(2, 10, 0, 0)
            };
            body.Children.Add(_footerStatus);

            outer.Children.Add(body);
            card.Child = outer;
            Content = card;
        }

        private Border MakeSection(string bg, string border)
        {
            return new Border
            {
                Background = BrushFromHex(bg),
                BorderBrush = BrushFromHex(border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 10, 12, 10)
            };
        }

        private TextBlock MakeSectionTitle(string title, string color)
        {
            return new TextBlock
            {
                Text = title,
                Foreground = BrushFromHex(color),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 4)
            };
        }

        private Button MakeBtn(string label, string hoverHex, string textHex, string bgHex)
        {
            var b = new Button
            {
                Content = label,
                Foreground = BrushFromHex(textHex),
                Background = BrushFromHex(bgHex),
                BorderBrush = BrushFromHex("#33415C"),
                BorderThickness = new Thickness(1),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(10, 5, 10, 5),
                Cursor = Cursors.Hand
            };
            var tmpl = new ControlTemplate(typeof(Button));
            var bf = new FrameworkElementFactory(typeof(Border));
            bf.Name = "B";
            bf.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            bf.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bf.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            bf.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            bf.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            bf.AppendChild(cp);
            tmpl.VisualTree = bf;
            var hov = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hov.Setters.Add(new Setter(Border.BorderBrushProperty, BrushFromHex(hoverHex), "B"));
            tmpl.Triggers.Add(hov);
            b.Template = tmpl;
            return b;
        }

        private void RefreshModuleStates()
        {
            foreach (var m in _modules)
            {
                bool running = Process.GetProcessesByName(m.ProcessName).Length > 0;
                if (m.StatusDot != null) m.StatusDot.Foreground = BrushFromHex(running ? "#22C55E" : "#64748B");
                if (m.ToggleBtn != null) m.ToggleBtn.Content = running ? "Detener" : "Iniciar";
            }
        }

        private void ToggleModule(ModuleDef m)
        {
            var procs = Process.GetProcessesByName(m.ProcessName);
            if (procs.Length > 0)
            {
                foreach (var p in procs) { try { p.Kill(); } catch { } }
                SetStatus(m.Name + " detenido.");
            }
            else if (File.Exists(m.ExePath))
            {
                StartSafe(m.ExePath, m.StartupArgs);
                SetStatus(m.Name + " iniciado.");
            }
            RefreshModuleStates();
        }

        private void StartAllModules()
        {
            foreach (var m in _modules)
            {
                if (Process.GetProcessesByName(m.ProcessName).Length == 0 && File.Exists(m.ExePath))
                {
                    StartSafe(m.ExePath, m.StartupArgs);
                }
            }
            SetStatus("Todos los módulos de ZenSuite iniciados.");
            RefreshModuleStates();
        }

        private void SetModuleAutoStart(ModuleDef m, bool enable)
        {
            string lnk = IOPath.Combine(_startupDir, m.Name + ".lnk");
            try
            {
                if (enable)
                {
                    string ps = "$ws=New-Object -ComObject WScript.Shell; $s=$ws.CreateShortcut('" + lnk + "'); $s.TargetPath='" + m.ExePath + "'; $s.Arguments='" + m.StartupArgs + "'; $s.WorkingDirectory='" + IOPath.GetDirectoryName(m.ExePath) + "'; $s.Save()";
                    StartHidden("powershell.exe", "-NoProfile -WindowStyle Hidden -Command \"" + ps + "\"");
                    SetStatus("Inicio automático activado para " + m.Name);
                }
                else
                {
                    if (File.Exists(lnk)) File.Delete(lnk);
                    SetStatus("Inicio automático desactivado para " + m.Name);
                }
            }
            catch { }
        }

        private void ApplyGlobalTheme(int idx)
        {
            _themeIndex = idx;
            try { File.WriteAllText(_themeFile, idx.ToString()); } catch { }
            if (File.Exists(_syncScript))
            {
                StartHidden("powershell.exe", "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + _syncScript + "\" -ThemeIndex " + idx);
            }
            BuildUi();
            RefreshModuleStates();
            SetStatus("Tema sincronizado: " + _themeNames[idx] + " (Suite + Windows Terminal)");
        }

        private void RunMode(string m)
        {
            if (File.Exists(_modesScript))
            {
                StartHidden("powershell.exe", "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + _modesScript + "\" -Modo " + m);
                SetStatus("Modo " + m + " ejecutado.");
            }
        }

        private void SetStatus(string msg)
        {
            if (_footerStatus != null) _footerStatus.Text = msg;
        }

        private void StartHidden(string file, string args)
        {
            try { Process.Start(new ProcessStartInfo { FileName = file, Arguments = args, UseShellExecute = false, CreateNoWindow = true }); } catch { }
        }

        private void StartSafe(string file, string args)
        {
            try { Process.Start(new ProcessStartInfo { FileName = file, Arguments = args, UseShellExecute = true }); } catch { }
        }
    }

    public static class Program
    {
        private static Mutex _mutex;

        [STAThread]
        public static void Main()
        {
            bool createdNew;
            _mutex = new Mutex(true, "ZenSuite_SingleInstance_Mutex", out createdNew);
            if (!createdNew) return;

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.Startup += delegate { new SuiteWindow().Show(); };
            app.Run();
        }
    }
}
