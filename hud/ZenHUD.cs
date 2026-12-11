using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using MediaColor = System.Windows.Media.Color;
using MediaBrush = System.Windows.Media.SolidColorBrush;
using IOPath = System.IO.Path;

namespace ZenHUD
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    public class TodoItem
    {
        public bool Done { get; set; }
        public string Text { get; set; }
    }

    public class HudTheme
    {
        public string Name { get; set; }
        public string BgTop { get; set; }
        public string BgBottom { get; set; }
        public string SectionBg { get; set; }
        public string Border { get; set; }
        public string TextPrimary { get; set; }
        public string TextMuted { get; set; }
        public string Accent1 { get; set; }
        public string Accent2 { get; set; }
        public string Accent3 { get; set; }
        public string Accent4 { get; set; }
        public string TrackBg { get; set; }
        public string BtnBg { get; set; }
        public string BtnHoverBg { get; set; }
        public string InputBg { get; set; }
    }

    public class HudWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        private const byte VK_MEDIA_PREV_TRACK = 0xB1;
        private const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        private readonly List<HudTheme> _themes = new List<HudTheme>
        {
            new HudTheme
            {
                Name = "Obsidian",
                BgTop = "#E8141822", BgBottom = "#EA0D1017", SectionBg = "#551C2232",
                Border = "#33415C", TextPrimary = "#EDF2F7", TextMuted = "#8A95AC",
                Accent1 = "#89B4FA", Accent2 = "#74C7EC", Accent3 = "#CBA6F7", Accent4 = "#94E2D5",
                TrackBg = "#20283A", BtnBg = "#1A2030", BtnHoverBg = "#263047", InputBg = "#141925"
            },
            new HudTheme
            {
                Name = "Aurora",
                BgTop = "#E80F1E28", BgBottom = "#EC131124", SectionBg = "#55182B3A",
                Border = "#2B4F5C", TextPrimary = "#EBF9F7", TextMuted = "#84AAB3",
                Accent1 = "#2DD4BF", Accent2 = "#38BDF8", Accent3 = "#A78BFA", Accent4 = "#34D399",
                TrackBg = "#1A2E3B", BtnBg = "#152633", BtnHoverBg = "#1F394A", InputBg = "#11202B"
            },
            new HudTheme
            {
                Name = "Sakura Night",
                BgTop = "#E8211524", BgBottom = "#EC140E1A", SectionBg = "#55301E36",
                Border = "#56335A", TextPrimary = "#FDF2F8", TextMuted = "#B695B8",
                Accent1 = "#F472B6", Accent2 = "#F9A8D4", Accent3 = "#C084FC", Accent4 = "#FDA4AF",
                TrackBg = "#2D1D33", BtnBg = "#27182D", BtnHoverBg = "#3B2444", InputBg = "#1E1324"
            },
            new HudTheme
            {
                Name = "Amber Dusk",
                BgTop = "#E8221A15", BgBottom = "#EC14110F", SectionBg = "#5533261D",
                Border = "#5B412D", TextPrimary = "#FEF6EE", TextMuted = "#B8A08E",
                Accent1 = "#F59E0B", Accent2 = "#FB923C", Accent3 = "#FBBF24", Accent4 = "#F87171",
                TrackBg = "#2E231C", BtnBg = "#271D17", BtnHoverBg = "#3B2C22", InputBg = "#1E1611"
            },
            new HudTheme
            {
                Name = "Frosted Glass",
                BgTop = "#E6F4F7FC", BgBottom = "#EAE5ECF6", SectionBg = "#88FFFFFF",
                Border = "#C2CFE0", TextPrimary = "#1A2233", TextMuted = "#5B6880",
                Accent1 = "#2563EB", Accent2 = "#0EA5E9", Accent3 = "#7C3AED", Accent4 = "#0D9488",
                TrackBg = "#D6DFEC", BtnBg = "#E9EFF8", BtnHoverBg = "#D7E3F5", InputBg = "#F8FAFD"
            }
        };

        private int _themeIndex = 0;
        private HudTheme _theme;

        // UI Elements
        private Border _mainCard;
        private Border _topAccentBar;
        private TextBlock _timeText;
        private TextBlock _secText;
        private TextBlock _dateText;
        private TextBlock _batteryBadge;
        private Button _themeBtn;
        private Button _collapseBtn;
        private StackPanel _expandablePanel;

        // Metrics
        private TextBlock _cpuValText;
        private Border _cpuBarFill;
        private Polyline _cpuSpark;
        private List<double> _cpuHistory = new List<double>();

        private TextBlock _gpuLabelText;
        private TextBlock _gpuValText;
        private TextBlock _gpuTempBadge;
        private Border _gpuBarFill;
        private Polyline _gpuSpark;
        private List<double> _gpuHistory = new List<double>();
        private bool _gpuPollBusy = false;

        private TextBlock _ramValText;
        private Border _ramBarFill;
        private TextBlock _diskValText;
        private Border _diskBarFill;

        // Focus Timer
        private TextBlock _timerDisplay;
        private Button _timerToggleBtn;
        private int _timerPresetSeconds = 25 * 60;
        private int _timerRemainingSeconds = 25 * 60;
        private bool _timerRunning = false;

        // Tasks
        private TextBox _taskInput;
        private TextBlock _taskPlaceholder;
        private StackPanel _tasksListPanel;
        private List<TodoItem> _tasks = new List<TodoItem>();

        private TextBlock _statusText;
        private PerformanceCounter _cpuCounter;
        private DispatcherTimer _clockTimer;
        private DispatcherTimer _statsTimer;
        private Forms.NotifyIcon _trayIcon;

        private bool _locked = false;
        private bool _collapsed = false;
        private bool _isClosingApp = false;

        private Rect _workArea;
        private int _monitorIndex = 0;
        private readonly string _hudDir = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\hud";
        private string _posFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\hud\hud_pos_0.txt";
        private readonly string _collapsedFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\hud\hud_collapsed.txt";
        private readonly string _tasksFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\hud\hud_tasks.txt";
        private readonly string _themeFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\hud\hud_theme.txt";
        private readonly string _modesScript = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\modes.ps1";
        private readonly string _startupShortcut = IOPath.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Startup), "ZenHUD.lnk");
        private readonly CultureInfo _esCulture = new CultureInfo("es-ES");

        public HudWindow(Rect workArea, int monitorIndex, bool createTray)
        {
            _workArea = workArea;
            _monitorIndex = monitorIndex;
            _posFile = IOPath.Combine(_hudDir, "hud_pos_" + monitorIndex + ".txt");

            Title = "ZenHUD";
            Width = 304;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            Topmost = false;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;

            LoadThemeIndex();
            try { if (File.Exists(_collapsedFile)) _collapsed = (File.ReadAllText(_collapsedFile).Trim() == "1"); } catch { }
            _theme = _themes[_themeIndex];
            LoadTasks();
            BuildUi();
            RenderTasks();
            InitCpuCounter();
            if (createTray) SetupTrayIcon();
            RestoreOrDefaultPosition();

            SourceInitialized += OnSourceInitialized;
            MouseLeftButtonDown += OnMouseDrag;
            Closing += OnWindowClosing;

            UpdateClockAndTimer();
            UpdateStats();

            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _clockTimer.Tick += delegate { UpdateClockAndTimer(); };
            _clockTimer.Start();

            _statsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _statsTimer.Tick += delegate
            {
                int prev = _themeIndex;
                LoadThemeIndex();
                if (_themeIndex != prev)
                {
                    _theme = _themes[_themeIndex];
                    BuildUi();
                    RenderTasks();
                    UpdateClockAndTimer();
                    RenderTimerDisplay();
                }
                UpdateStats();
            };
            _statsTimer.Start();
        }

        private static MediaColor ColorFromHex(string hex)
        {
            return (MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        }

        private static MediaBrush BrushFromHex(string hex)
        {
            return new MediaBrush(ColorFromHex(hex));
        }

        private static LinearGradientBrush GradBrush(string hex1, string hex2, double angle)
        {
            return new LinearGradientBrush(ColorFromHex(hex1), ColorFromHex(hex2), angle);
        }

        private System.Windows.Media.Brush MetricBrushForPercent(double pct, string normalHex1, string normalHex2)
        {
            if (pct >= 85.0) return GradBrush("#F38BA8", "#EF4444", 0);
            if (pct >= 70.0) return GradBrush("#FBBF24", "#F59E0B", 0);
            return GradBrush(normalHex1, normalHex2, 0);
        }

        private void LoadThemeIndex()
        {
            try
            {
                if (File.Exists(_themeFile))
                {
                    int idx;
                    if (int.TryParse(File.ReadAllText(_themeFile).Trim(), out idx) && idx >= 0 && idx < _themes.Count)
                    {
                        _themeIndex = idx;
                    }
                }
            }
            catch { }
        }

        private void SaveThemeIndex()
        {
            try { File.WriteAllText(_themeFile, _themeIndex.ToString()); } catch { }
        }

        private void SwitchTheme(int newIndex)
        {
            _themeIndex = (newIndex + _themes.Count) % _themes.Count;
            _theme = _themes[_themeIndex];
            SaveThemeIndex();
            string syncScript = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\sync-theme.ps1";
            if (File.Exists(syncScript))
            {
                StartHiddenPs("& '" + syncScript + "' -ThemeIndex " + _themeIndex);
            }
            string savedTaskDraft = (_taskInput != null) ? _taskInput.Text : "";
            BuildUi();
            RenderTasks();
            if (_taskInput != null && !string.IsNullOrEmpty(savedTaskDraft))
            {
                _taskInput.Text = savedTaskDraft;
            }
            UpdateClockAndTimer();
            RenderTimerDisplay();
            UpdateStats();
            RedrawSparkline(_cpuSpark, _cpuHistory, _theme.Accent1);
            RedrawSparkline(_gpuSpark, _gpuHistory, _theme.Accent2);
            ShowStatus("Tema: " + _theme.Name, _theme.Accent1);
        }

        private void BuildUi()
        {
            _mainCard = new Border
            {
                Margin = new Thickness(12),
                Background = GradBrush(_theme.BgTop, _theme.BgBottom, 135),
                BorderBrush = BrushFromHex(_theme.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(18),
                ClipToBounds = true,
                Effect = new DropShadowEffect
                {
                    Color = MediaColor.FromRgb(0, 0, 0),
                    BlurRadius = 22,
                    ShadowDepth = 6,
                    Opacity = (_theme.Name == "Frosted Glass") ? 0.25 : 0.55
                }
            };

            var outerStack = new StackPanel();

            // Sleek top gradient accent line
            _topAccentBar = new Border
            {
                Height = 3,
                Background = GradBrush(_theme.Accent1, _theme.Accent3, 0)
            };
            outerStack.Children.Add(_topAccentBar);

            var root = new StackPanel { Margin = new Thickness(16, 12, 16, 14) };

            // Header: Clock + Theme button + Collapse button
            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var clockStack = new StackPanel();
            var clockRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };

            _timeText = new TextBlock
            {
                Text = "00:00",
                Foreground = BrushFromHex(_theme.TextPrimary),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI Light"),
                FontSize = 38,
                LineHeight = 40
            };

            _secText = new TextBlock
            {
                Text = "00",
                Foreground = BrushFromHex(_theme.Accent1),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(5, 0, 0, 6)
            };

            clockRow.Children.Add(_timeText);
            clockRow.Children.Add(_secText);
            clockStack.Children.Add(clockRow);

            var subDateRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 1, 0, 0) };
            _dateText = new TextBlock
            {
                Text = "",
                Foreground = BrushFromHex(_theme.TextMuted),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 11.5
            };
            _batteryBadge = new TextBlock
            {
                Text = "",
                Foreground = BrushFromHex(_theme.Accent4),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(8, 0, 0, 0),
                Visibility = Visibility.Collapsed
            };
            subDateRow.Children.Add(_dateText);
            subDateRow.Children.Add(_batteryBadge);
            clockStack.Children.Add(subDateRow);

            Grid.SetColumn(clockStack, 0);
            headerGrid.Children.Add(clockStack);

            var headerBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            _themeBtn = CreateSmallButton("◐", _theme.Accent3, 26);
            _themeBtn.ToolTip = "Cambiar tema (" + _theme.Name + ")";
            _themeBtn.Click += delegate { SwitchTheme(_themeIndex + 1); };

            _collapseBtn = CreateSmallButton(_collapsed ? "▾" : "▴", _theme.Accent1, 26);
            _collapseBtn.Margin = new Thickness(5, 0, 0, 0);
            _collapseBtn.ToolTip = "Modo compacto / completo";
            _collapseBtn.Click += delegate { ToggleCollapse(); };

            headerBtns.Children.Add(_themeBtn);
            headerBtns.Children.Add(_collapseBtn);
            Grid.SetColumn(headerBtns, 1);
            headerGrid.Children.Add(headerBtns);

            root.Children.Add(headerGrid);

            // SECTION 1: Hardware Metrics (CPU + GPU with live sparklines + RAM + Disk)
            var metricsCard = CreateSectionCard(10);
            var metricsStack = new StackPanel();

            metricsStack.Children.Add(CreateSparkMetricRow("CPU", _theme.Accent1, _theme.Accent2, out _cpuValText, out _cpuBarFill, out _cpuSpark));

            // GPU block (with temp badge + sparkline)
            var gpuPanel = CreateGpuMetricRow();
            gpuPanel.Margin = new Thickness(0, 9, 0, 0);
            metricsStack.Children.Add(gpuPanel);

            var ramRow = CreateSimpleMetricRow("RAM", _theme.Accent3, _theme.Accent1, out _ramValText, out _ramBarFill);
            ramRow.Margin = new Thickness(0, 9, 0, 0);
            metricsStack.Children.Add(ramRow);

            var diskRow = CreateSimpleMetricRow("DISCO C:", _theme.Accent4, _theme.Accent2, out _diskValText, out _diskBarFill);
            diskRow.Margin = new Thickness(0, 8, 0, 0);
            metricsStack.Children.Add(diskRow);

            metricsCard.Child = metricsStack;
            root.Children.Add(metricsCard);

            // Expandable panel
            _expandablePanel = new StackPanel
            {
                Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible
            };

            // SECTION 2: Media + Quick Actions + Focus Timer
            var toolsCard = CreateSectionCard(9);
            var toolsStack = new StackPanel();

            var quickGrid = new Grid();
            quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var mediaPanel = new StackPanel { Orientation = Orientation.Horizontal };
            var btnPrev = CreateSmallButton("⏮", _theme.Accent1, 28);
            btnPrev.ToolTip = "Anterior";
            btnPrev.Click += delegate { SendMediaKey(VK_MEDIA_PREV_TRACK); ShowStatus("Pista anterior", _theme.Accent1); };
            var btnPlay = CreateSmallButton("⏯", _theme.Accent4, 34);
            btnPlay.Margin = new Thickness(4, 0, 4, 0);
            btnPlay.ToolTip = "Reproducir / Pausar";
            btnPlay.Click += delegate { SendMediaKey(VK_MEDIA_PLAY_PAUSE); ShowStatus("Play / Pausa", _theme.Accent4); };
            var btnNext = CreateSmallButton("⏭", _theme.Accent1, 28);
            btnNext.ToolTip = "Siguiente";
            btnNext.Click += delegate { SendMediaKey(VK_MEDIA_NEXT_TRACK); ShowStatus("Siguiente pista", _theme.Accent1); };
            mediaPanel.Children.Add(btnPrev);
            mediaPanel.Children.Add(btnPlay);
            mediaPanel.Children.Add(btnNext);
            Grid.SetColumn(mediaPanel, 0);
            quickGrid.Children.Add(mediaPanel);

            var sysPanel = new StackPanel { Orientation = Orientation.Horizontal };
            var btnTerm = CreateSmallButton(">_", _theme.Accent3, 32);
            btnTerm.ToolTip = "Abrir Windows Terminal";
            btnTerm.Click += delegate { StartSafe("wt.exe", ""); ShowStatus("Abriendo Terminal", _theme.Accent3); };
            var btnIcons = CreateSmallButton("⊞", _theme.Accent2, 30);
            btnIcons.Margin = new Thickness(4, 0, 0, 0);
            btnIcons.ToolTip = "Mostrar / ocultar iconos del escritorio";
            btnIcons.Click += delegate { ToggleDesktopIcons(); };
            sysPanel.Children.Add(btnTerm);
            sysPanel.Children.Add(btnIcons);
            Grid.SetColumn(sysPanel, 2);
            quickGrid.Children.Add(sysPanel);

            toolsStack.Children.Add(quickGrid);

            toolsStack.Children.Add(new Border
            {
                Height = 1,
                Background = BrushFromHex(_theme.TrackBg),
                Margin = new Thickness(0, 9, 0, 8)
            });

            // Focus timer
            var timerHeader = new Grid();
            timerHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            timerHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var timerLabel = new TextBlock
            {
                Text = "FOCUS",
                Foreground = BrushFromHex(_theme.TextMuted),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(timerLabel, 0);
            timerHeader.Children.Add(timerLabel);

            var presetPanel = new StackPanel { Orientation = Orientation.Horizontal };
            presetPanel.Children.Add(CreateTinyPreset("25m", 25));
            presetPanel.Children.Add(CreateTinyPreset("50m", 50));
            presetPanel.Children.Add(CreateTinyPreset("5m", 5));
            Grid.SetColumn(presetPanel, 1);
            timerHeader.Children.Add(presetPanel);
            toolsStack.Children.Add(timerHeader);

            var timerRow = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            timerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            timerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _timerDisplay = new TextBlock
            {
                Text = "25:00",
                Foreground = BrushFromHex(_theme.TextPrimary),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Code"),
                FontSize = 19,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_timerDisplay, 0);
            timerRow.Children.Add(_timerDisplay);

            var timerBtns = new StackPanel { Orientation = Orientation.Horizontal };
            _timerToggleBtn = CreateSmallButton(_timerRunning ? "⏸" : "▶", _theme.Accent4, 32);
            _timerToggleBtn.Click += delegate { ToggleFocusTimer(); };
            var resetTimerBtn = CreateSmallButton("↺", _theme.Accent1, 28);
            resetTimerBtn.Margin = new Thickness(5, 0, 0, 0);
            resetTimerBtn.ToolTip = "Reiniciar temporizador";
            resetTimerBtn.Click += delegate { ResetFocusTimer(); };
            timerBtns.Children.Add(_timerToggleBtn);
            timerBtns.Children.Add(resetTimerBtn);
            Grid.SetColumn(timerBtns, 1);
            timerRow.Children.Add(timerBtns);
            toolsStack.Children.Add(timerRow);

            toolsCard.Child = toolsStack;
            _expandablePanel.Children.Add(toolsCard);

            // SECTION 3: Quick Tasks
            var tasksCard = CreateSectionCard(9);
            var tasksStack = new StackPanel();

            var taskHeader = new TextBlock
            {
                Text = "TAREAS RÁPIDAS",
                Foreground = BrushFromHex(_theme.TextMuted),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 6)
            };
            tasksStack.Children.Add(taskHeader);

            var inputBorder = new Border
            {
                Background = BrushFromHex(_theme.InputBg),
                BorderBrush = BrushFromHex(_theme.TrackBg),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 6)
            };
            var inputGrid = new Grid();
            _taskPlaceholder = new TextBlock
            {
                Text = "+ Añadir tarea y Enter...",
                Foreground = BrushFromHex(_theme.TextMuted),
                Opacity = 0.65,
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 11.5,
                IsHitTestVisible = false
            };
            _taskInput = new TextBox
            {
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = BrushFromHex(_theme.TextPrimary),
                CaretBrush = BrushFromHex(_theme.Accent1),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 11.5,
                Padding = new Thickness(0)
            };
            _taskInput.TextChanged += delegate
            {
                _taskPlaceholder.Visibility = string.IsNullOrEmpty(_taskInput.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            _taskInput.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    string txt = (_taskInput.Text ?? "").Trim();
                    if (!string.IsNullOrEmpty(txt))
                    {
                        _tasks.Insert(0, new TodoItem { Done = false, Text = txt });
                        _taskInput.Text = "";
                        SaveTasks();
                        RenderTasks();
                    }
                    e.Handled = true;
                }
            };
            inputGrid.Children.Add(_taskPlaceholder);
            inputGrid.Children.Add(_taskInput);
            inputBorder.Child = inputGrid;
            tasksStack.Children.Add(inputBorder);

            _tasksListPanel = new StackPanel();
            tasksStack.Children.Add(_tasksListPanel);

            tasksCard.Child = tasksStack;
            _expandablePanel.Children.Add(tasksCard);

            // Modes row
            var modeGrid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var btnEstudio = CreateModeButton("Estudio", _theme.Accent4, "estudio");
            Grid.SetColumn(btnEstudio, 0);
            var btnGaming = CreateModeButton("Gaming", _theme.Accent3, "gaming");
            Grid.SetColumn(btnGaming, 2);
            var btnLimpio = CreateModeButton("Limpio", _theme.Accent1, "limpio");
            Grid.SetColumn(btnLimpio, 4);

            modeGrid.Children.Add(btnEstudio);
            modeGrid.Children.Add(btnGaming);
            modeGrid.Children.Add(btnLimpio);
            _expandablePanel.Children.Add(modeGrid);

            root.Children.Add(_expandablePanel);

            // Status toast
            _statusText = new TextBlock
            {
                Text = "",
                Foreground = BrushFromHex(_theme.Accent1),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 7, 0, 0),
                Visibility = Visibility.Collapsed
            };
            root.Children.Add(_statusText);

            outerStack.Children.Add(root);
            _mainCard.Child = outerStack;
            _mainCard.ContextMenu = BuildContextMenu();
            Content = _mainCard;
        }

        private Border CreateSectionCard(double topMargin)
        {
            return new Border
            {
                Margin = new Thickness(0, topMargin, 0, 0),
                Padding = new Thickness(11, 9, 11, 9),
                Background = BrushFromHex(_theme.SectionBg),
                BorderBrush = BrushFromHex(_theme.TrackBg),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11)
            };
        }

        private StackPanel CreateSparkMetricRow(string label, string hex1, string hex2, out TextBlock valueText, out Border fillBar, out Polyline sparkline)
        {
            var container = new StackPanel();
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var lbl = new TextBlock
            {
                Text = label,
                Foreground = BrushFromHex(_theme.TextMuted),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold
            };
            Grid.SetColumn(lbl, 0);

            valueText = new TextBlock
            {
                Text = "0%",
                Foreground = BrushFromHex(_theme.TextPrimary),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Code"),
                FontSize = 10.5
            };
            Grid.SetColumn(valueText, 1);

            header.Children.Add(lbl);
            header.Children.Add(valueText);
            container.Children.Add(header);

            // Live sparkline canvas
            var sparkCanvas = new Canvas
            {
                Height = 18,
                Margin = new Thickness(0, 3, 0, 3),
                ClipToBounds = true
            };
            sparkline = new Polyline
            {
                Stroke = BrushFromHex(hex1),
                StrokeThickness = 1.6,
                StrokeLineJoin = PenLineJoin.Round
            };
            sparkCanvas.Children.Add(sparkline);
            container.Children.Add(sparkCanvas);

            var track = new Border
            {
                Height = 5,
                CornerRadius = new CornerRadius(3),
                Background = BrushFromHex(_theme.TrackBg),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            fillBar = new Border
            {
                Height = 5,
                Width = 8,
                CornerRadius = new CornerRadius(3),
                Background = GradBrush(hex1, hex2, 0),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            track.Child = fillBar;
            container.Children.Add(track);

            return container;
        }

        private StackPanel CreateGpuMetricRow()
        {
            var container = new StackPanel();
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _gpuLabelText = new TextBlock
            {
                Text = "GPU",
                Foreground = BrushFromHex(_theme.TextMuted),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_gpuLabelText, 0);

            _gpuTempBadge = new TextBlock
            {
                Text = "--°C",
                Foreground = BrushFromHex(_theme.Accent4),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Code"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_gpuTempBadge, 1);

            _gpuValText = new TextBlock
            {
                Text = "--%",
                Foreground = BrushFromHex(_theme.TextPrimary),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Code"),
                FontSize = 10.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_gpuValText, 2);

            header.Children.Add(_gpuLabelText);
            header.Children.Add(_gpuTempBadge);
            header.Children.Add(_gpuValText);
            container.Children.Add(header);

            var sparkCanvas = new Canvas
            {
                Height = 18,
                Margin = new Thickness(0, 3, 0, 3),
                ClipToBounds = true
            };
            _gpuSpark = new Polyline
            {
                Stroke = BrushFromHex(_theme.Accent2),
                StrokeThickness = 1.6,
                StrokeLineJoin = PenLineJoin.Round
            };
            sparkCanvas.Children.Add(_gpuSpark);
            container.Children.Add(sparkCanvas);

            var track = new Border
            {
                Height = 5,
                CornerRadius = new CornerRadius(3),
                Background = BrushFromHex(_theme.TrackBg),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            _gpuBarFill = new Border
            {
                Height = 5,
                Width = 8,
                CornerRadius = new CornerRadius(3),
                Background = GradBrush(_theme.Accent2, _theme.Accent3, 0),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            track.Child = _gpuBarFill;
            container.Children.Add(track);

            return container;
        }

        private StackPanel CreateSimpleMetricRow(string label, string hex1, string hex2, out TextBlock valueText, out Border fillBar)
        {
            var container = new StackPanel();
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var lbl = new TextBlock
            {
                Text = label,
                Foreground = BrushFromHex(_theme.TextMuted),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold
            };
            Grid.SetColumn(lbl, 0);

            valueText = new TextBlock
            {
                Text = "0%",
                Foreground = BrushFromHex(_theme.TextPrimary),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Code"),
                FontSize = 10.5
            };
            Grid.SetColumn(valueText, 1);

            header.Children.Add(lbl);
            header.Children.Add(valueText);
            container.Children.Add(header);

            var track = new Border
            {
                Height = 5,
                CornerRadius = new CornerRadius(3),
                Background = BrushFromHex(_theme.TrackBg),
                Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            fillBar = new Border
            {
                Height = 5,
                Width = 8,
                CornerRadius = new CornerRadius(3),
                Background = GradBrush(hex1, hex2, 0),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            track.Child = fillBar;
            container.Children.Add(track);

            return container;
        }

        private Button CreateSmallButton(string text, string hoverBorderHex, double width)
        {
            var btn = new Button
            {
                Content = text,
                Width = width,
                Height = 25,
                Foreground = BrushFromHex(_theme.TextPrimary),
                Background = BrushFromHex(_theme.BtnBg),
                BorderBrush = BrushFromHex(_theme.TrackBg),
                BorderThickness = new Thickness(1),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
            ApplyRoundedButtonTemplate(btn, hoverBorderHex, 7);
            return btn;
        }

        private Button CreateTinyPreset(string label, int minutes)
        {
            var btn = new Button
            {
                Content = label,
                Foreground = BrushFromHex(_theme.TextMuted),
                Background = BrushFromHex(_theme.BtnBg),
                BorderBrush = BrushFromHex(_theme.TrackBg),
                BorderThickness = new Thickness(1),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 10,
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = Cursors.Hand
            };
            ApplyRoundedButtonTemplate(btn, _theme.Accent1, 5);
            btn.Click += delegate
            {
                _timerRunning = false;
                _timerToggleBtn.Content = "▶";
                _timerPresetSeconds = minutes * 60;
                _timerRemainingSeconds = _timerPresetSeconds;
                RenderTimerDisplay();
            };
            return btn;
        }

        private Button CreateModeButton(string text, string accentHex, string modeArg)
        {
            var btn = new Button
            {
                Content = text,
                Foreground = BrushFromHex(_theme.TextPrimary),
                Background = BrushFromHex(_theme.BtnBg),
                BorderBrush = BrushFromHex(_theme.TrackBg),
                BorderThickness = new Thickness(1),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(0, 6, 0, 6),
                Cursor = Cursors.Hand
            };
            ApplyRoundedButtonTemplate(btn, accentHex, 8);
            btn.Click += delegate { TriggerMode(modeArg, text, accentHex); };
            return btn;
        }

        private void ApplyRoundedButtonTemplate(Button btn, string hoverBorderHex, double radius)
        {
            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "BtnBorder";
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(presenter);
            template.VisualTree = borderFactory;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, BrushFromHex(_theme.BtnHoverBg), "BtnBorder"));
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, BrushFromHex(hoverBorderHex), "BtnBorder"));
            template.Triggers.Add(hover);

            btn.Template = template;
        }

        private void RedrawSparkline(Polyline poly, List<double> history, string colorHex)
        {
            if (poly == null || history.Count < 2) return;
            double width = 224.0;
            double height = 16.0;
            var pts = new PointCollection();
            int n = history.Count;
            double step = width / Math.Max(1, n - 1);
            for (int i = 0; i < n; i++)
            {
                double x = i * step;
                double val = Math.Max(0.0, Math.Min(100.0, history[i]));
                double y = height - (val / 100.0) * (height - 2.0) - 1.0;
                pts.Add(new System.Windows.Point(x, y));
            }
            poly.Points = pts;
            poly.Stroke = BrushFromHex(colorHex);
        }

        private void PushHistory(List<double> history, double value)
        {
            history.Add(value);
            if (history.Count > 24) history.RemoveAt(0);
        }

        private void ToggleCollapse()
        {
            _collapsed = !_collapsed;
            _expandablePanel.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
            _collapseBtn.Content = _collapsed ? "▾" : "▴";
            try { File.WriteAllText(_collapsedFile, _collapsed ? "1" : "0"); } catch { }
        }

        private void ToggleFocusTimer()
        {
            _timerRunning = !_timerRunning;
            _timerToggleBtn.Content = _timerRunning ? "⏸" : "▶";
            if (_timerRunning && _timerRemainingSeconds <= 0)
            {
                _timerRemainingSeconds = _timerPresetSeconds;
            }
            RenderTimerDisplay();
        }

        private void ResetFocusTimer()
        {
            _timerRunning = false;
            _timerToggleBtn.Content = "▶";
            _timerRemainingSeconds = _timerPresetSeconds;
            RenderTimerDisplay();
        }

        private void RenderTimerDisplay()
        {
            if (_timerDisplay == null) return;
            int mins = _timerRemainingSeconds / 60;
            int secs = _timerRemainingSeconds % 60;
            _timerDisplay.Text = string.Format("{0:00}:{1:00}", mins, secs);
            _timerDisplay.Foreground = _timerRunning ? BrushFromHex(_theme.Accent4) : BrushFromHex(_theme.TextPrimary);
        }

        private void RenderTasks()
        {
            _tasksListPanel.Children.Clear();
            int shown = 0;
            for (int i = 0; i < _tasks.Count && shown < 5; i++)
            {
                int idx = i;
                var item = _tasks[idx];
                var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var txt = new TextBlock
                {
                    Text = (item.Done ? "✓ " : "• ") + item.Text,
                    Foreground = item.Done ? BrushFromHex(_theme.TextMuted) : BrushFromHex(_theme.TextPrimary),
                    Opacity = item.Done ? 0.6 : 1.0,
                    FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                    FontSize = 11.5,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Cursor = Cursors.Hand,
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (item.Done) txt.TextDecorations = TextDecorations.Strikethrough;
                txt.MouseLeftButtonUp += delegate
                {
                    _tasks[idx].Done = !_tasks[idx].Done;
                    SaveTasks();
                    RenderTasks();
                };
                Grid.SetColumn(txt, 0);
                row.Children.Add(txt);

                var del = new TextBlock
                {
                    Text = "✕",
                    Foreground = BrushFromHex(_theme.TextMuted),
                    FontSize = 10.5,
                    Margin = new Thickness(8, 0, 2, 0),
                    Cursor = Cursors.Hand,
                    VerticalAlignment = VerticalAlignment.Center
                };
                del.MouseLeftButtonUp += delegate
                {
                    _tasks.RemoveAt(idx);
                    SaveTasks();
                    RenderTasks();
                };
                Grid.SetColumn(del, 1);
                row.Children.Add(del);

                _tasksListPanel.Children.Add(row);
                shown++;
            }
        }

        private void LoadTasks()
        {
            _tasks.Clear();
            try
            {
                if (File.Exists(_tasksFile))
                {
                    foreach (var line in File.ReadAllLines(_tasksFile))
                    {
                        if (line.Length >= 2 && (line[0] == '0' || line[0] == '1') && line[1] == '|')
                        {
                            _tasks.Add(new TodoItem { Done = (line[0] == '1'), Text = line.Substring(2) });
                        }
                    }
                }
            }
            catch { }
        }

        private void SaveTasks()
        {
            try
            {
                var lines = new List<string>();
                foreach (var t in _tasks)
                {
                    lines.Add((t.Done ? "1|" : "0|") + t.Text);
                }
                File.WriteAllLines(_tasksFile, lines.ToArray());
            }
            catch { }
        }

        private ContextMenu BuildContextMenu()
        {
            var cm = new ContextMenu();

            var themeMenu = new MenuItem { Header = "Tema visual" };
            for (int i = 0; i < _themes.Count; i++)
            {
                int capturedIdx = i;
                var ti = new MenuItem
                {
                    Header = _themes[i].Name,
                    IsCheckable = true,
                    IsChecked = (i == _themeIndex)
                };
                ti.Click += delegate { SwitchTheme(capturedIdx); };
                themeMenu.Items.Add(ti);
            }
            cm.Items.Add(themeMenu);

            var lockItem = new MenuItem { Header = "Bloquear posicion", IsCheckable = true, IsChecked = _locked };
            lockItem.Click += delegate { _locked = lockItem.IsChecked; };
            cm.Items.Add(lockItem);

            var topItem = new MenuItem { Header = "Siempre encima", IsCheckable = true, IsChecked = Topmost };
            topItem.Click += delegate { Topmost = topItem.IsChecked; };
            cm.Items.Add(topItem);

            var startupItem = new MenuItem
            {
                Header = "Iniciar con Windows",
                IsCheckable = true,
                IsChecked = File.Exists(_startupShortcut)
            };
            startupItem.Click += delegate { SetAutoStart(startupItem.IsChecked); };
            cm.Items.Add(startupItem);

            var resetItem = new MenuItem { Header = "Restablecer arriba-derecha" };
            resetItem.Click += delegate { SetDefaultPosition(); SavePosition(); };
            cm.Items.Add(resetItem);

            cm.Items.Add(new Separator());

            var exitItem = new MenuItem { Header = "Cerrar ZenHUD" };
            exitItem.Click += delegate { ShutdownApp(); };
            cm.Items.Add(exitItem);

            return cm;
        }

        private void SetAutoStart(bool enable)
        {
            try
            {
                if (enable)
                {
                    string exePath = IOPath.Combine(_hudDir, "ZenHUD.exe");
                    string ps = "$ws = New-Object -ComObject WScript.Shell; $s = $ws.CreateShortcut('" + _startupShortcut + "'); $s.TargetPath = '" + exePath + "'; $s.WorkingDirectory = '" + _hudDir + "'; $s.Save()";
                    StartHiddenPs(ps);
                    ShowStatus("Inicio automatico activado", _theme.Accent4);
                }
                else
                {
                    if (File.Exists(_startupShortcut)) File.Delete(_startupShortcut);
                    ShowStatus("Inicio automatico desactivado", _theme.Accent2);
                }
            }
            catch { }
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon();
            _trayIcon.Icon = SystemIcons.Information;
            _trayIcon.Text = "ZenHUD";
            _trayIcon.Visible = true;

            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Cambiar tema", null, delegate { Dispatcher.Invoke(delegate { SwitchTheme(_themeIndex + 1); }); });
            menu.Items.Add("Modo compacto / completo", null, delegate { Dispatcher.Invoke(ToggleCollapse); });
            menu.Items.Add("Restablecer posicion", null, delegate { Dispatcher.Invoke(delegate { SetDefaultPosition(); SavePosition(); }); });
            menu.Items.Add("Salir", null, delegate { Dispatcher.Invoke(ShutdownApp); });
            _trayIcon.ContextMenuStrip = menu;
        }

        private void ShutdownApp()
        {
            _isClosingApp = true;
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            if (_cpuCounter != null) _cpuCounter.Dispose();
            Application.Current.Shutdown();
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var helper = new WindowInteropHelper(this);
            int exStyle = GetWindowLong(helper.Handle, GWL_EXSTYLE);
            SetWindowLong(helper.Handle, GWL_EXSTYLE, exStyle | WS_EX_TOOLWINDOW);
        }

        private void OnMouseDrag(object sender, MouseButtonEventArgs e)
        {
            if (_locked) return;
            if (e.OriginalSource is TextBox) return;
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                try
                {
                    DragMove();
                    SavePosition();
                }
                catch { }
            }
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_isClosingApp) e.Cancel = true;
        }

        private void SetDefaultPosition()
        {
            Left = _workArea.Left + 18;
            Top = _workArea.Top + 56;
        }

        private void RestoreOrDefaultPosition()
        {
            try
            {
                if (File.Exists(_posFile))
                {
                    var parts = File.ReadAllText(_posFile).Trim().Split(',');
                    double x, y;
                    if (parts.Length == 2 &&
                        double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
                        double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y))
                    {
                        if (x >= _workArea.Left - 50 && x <= _workArea.Right - 40 && y >= _workArea.Top - 20 && y <= _workArea.Bottom - 40)
                        {
                            Left = x;
                            Top = y;
                            return;
                        }
                    }
                }
            }
            catch { }
            SetDefaultPosition();
        }

        private void SavePosition()
        {
            try
            {
                string data = Left.ToString(CultureInfo.InvariantCulture) + "," + Top.ToString(CultureInfo.InvariantCulture);
                File.WriteAllText(_posFile, data);
            }
            catch { }
        }

        private void InitCpuCounter()
        {
            try
            {
                _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                _cpuCounter.NextValue();
            }
            catch { _cpuCounter = null; }
        }

        private void UpdateClockAndTimer()
        {
            var now = DateTime.Now;
            _timeText.Text = now.ToString("HH:mm");
            _secText.Text = now.ToString("ss");
            string rawDate = now.ToString("ddd, d MMM", _esCulture);
            if (!string.IsNullOrEmpty(rawDate))
            {
                _dateText.Text = char.ToUpper(rawDate[0]) + rawDate.Substring(1);
            }

            if (_timerRunning)
            {
                if (_timerRemainingSeconds > 0)
                {
                    _timerRemainingSeconds--;
                    RenderTimerDisplay();
                }
                if (_timerRemainingSeconds <= 0)
                {
                    _timerRunning = false;
                    _timerToggleBtn.Content = "▶";
                    try { SystemSounds.Asterisk.Play(); } catch { }
                    ShowStatus("¡Sesión Focus completada!", _theme.Accent4);
                    RenderTimerDisplay();
                }
            }
        }

        private void UpdateStats()
        {
            double maxBarWidth = 224.0;

            // CPU
            try
            {
                if (_cpuCounter != null)
                {
                    double cpu = Math.Max(0.0, Math.Min(100.0, _cpuCounter.NextValue()));
                    _cpuValText.Text = string.Format("{0:0}%", cpu);
                    _cpuBarFill.Width = Math.Max(4.0, (cpu / 100.0) * maxBarWidth);
                    _cpuBarFill.Background = MetricBrushForPercent(cpu, _theme.Accent1, _theme.Accent2);
                    PushHistory(_cpuHistory, cpu);
                    RedrawSparkline(_cpuSpark, _cpuHistory, _theme.Accent1);
                }
            }
            catch { }

            // GPU (async via nvidia-smi so UI never blocks)
            PollGpuAsync(maxBarWidth);

            // RAM
            try
            {
                var mem = new MEMORYSTATUSEX();
                mem.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref mem))
                {
                    double totalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                    double usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
                    double pct = mem.dwMemoryLoad;
                    _ramValText.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0}/{1:0} GB ({2:0}%)", usedGb, totalGb, pct);
                    _ramBarFill.Width = Math.Max(4.0, (pct / 100.0) * maxBarWidth);
                    _ramBarFill.Background = MetricBrushForPercent(pct, _theme.Accent3, _theme.Accent1);
                }
            }
            catch { }

            // Disk C:
            try
            {
                var drive = new DriveInfo("C");
                if (drive.IsReady)
                {
                    double totalGb = drive.TotalSize / (1024.0 * 1024.0 * 1024.0);
                    double freeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                    double usedPct = ((totalGb - freeGb) / totalGb) * 100.0;
                    _diskValText.Text = string.Format(CultureInfo.InvariantCulture, "{0:0} GB libres ({1:0}%)", freeGb, usedPct);
                    _diskBarFill.Width = Math.Max(4.0, (usedPct / 100.0) * maxBarWidth);
                    _diskBarFill.Background = MetricBrushForPercent(usedPct, _theme.Accent4, _theme.Accent2);
                }
            }
            catch { }

            // Battery (only on laptops)
            try
            {
                var power = Forms.SystemInformation.PowerStatus;
                if (power.BatteryChargeStatus != Forms.BatteryChargeStatus.NoSystemBattery &&
                    power.BatteryChargeStatus != Forms.BatteryChargeStatus.Unknown)
                {
                    int pct = (int)Math.Round(power.BatteryLifePercent * 100);
                    bool charging = power.PowerLineStatus == Forms.PowerLineStatus.Online;
                    _batteryBadge.Text = (charging ? "⚡ " : "🔋 ") + pct + "%";
                    _batteryBadge.Foreground = (pct <= 20 && !charging) ? BrushFromHex("#F38BA8") : BrushFromHex(_theme.Accent4);
                    _batteryBadge.Visibility = Visibility.Visible;
                }
                else
                {
                    _batteryBadge.Visibility = Visibility.Collapsed;
                }
            }
            catch { }
        }

        private void PollGpuAsync(double maxBarWidth)
        {
            if (_gpuPollBusy) return;
            _gpuPollBusy = true;

            Task.Run(delegate
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "nvidia-smi",
                        Arguments = "--query-gpu=name,utilization.gpu,temperature.gpu,memory.used,memory.total --format=csv,noheader,nounits",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    };
                    using (var proc = Process.Start(psi))
                    {
                        string output = proc.StandardOutput.ReadToEnd();
                        proc.WaitForExit(1500);
                        if (!string.IsNullOrWhiteSpace(output))
                        {
                            var line = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0];
                            var p = line.Split(',');
                            if (p.Length >= 5)
                            {
                                string gpuName = p[0].Trim().Replace("NVIDIA GeForce ", "");
                                double util, temp, memUsed, memTotal;
                                double.TryParse(p[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out util);
                                double.TryParse(p[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out temp);
                                double.TryParse(p[3].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out memUsed);
                                double.TryParse(p[4].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out memTotal);

                                double vramUsedGb = memUsed / 1024.0;
                                double vramTotalGb = memTotal / 1024.0;

                                Dispatcher.Invoke(delegate
                                {
                                    _gpuLabelText.Text = gpuName;
                                    _gpuTempBadge.Text = string.Format("{0:0}°C", temp);
                                    if (temp >= 80.0) _gpuTempBadge.Foreground = BrushFromHex("#F38BA8");
                                    else if (temp >= 68.0) _gpuTempBadge.Foreground = BrushFromHex("#FBBF24");
                                    else _gpuTempBadge.Foreground = BrushFromHex(_theme.Accent4);

                                    _gpuValText.Text = string.Format(CultureInfo.InvariantCulture, "{0:0}% · {1:0.0}/{2:0.0}G", util, vramUsedGb, vramTotalGb);
                                    _gpuBarFill.Width = Math.Max(4.0, (Math.Min(100.0, util) / 100.0) * maxBarWidth);
                                    _gpuBarFill.Background = MetricBrushForPercent(util, _theme.Accent2, _theme.Accent3);
                                    PushHistory(_gpuHistory, util);
                                    RedrawSparkline(_gpuSpark, _gpuHistory, _theme.Accent2);
                                });
                            }
                        }
                    }
                }
                catch { }
                finally
                {
                    _gpuPollBusy = false;
                }
            });
        }

        private void SendMediaKey(byte vk)
        {
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private void ToggleDesktopIcons()
        {
            string cmd = "$p='HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced'; $cur=(Get-ItemProperty -Path $p -Name HideIcons -ErrorAction SilentlyContinue).HideIcons; $next=if($cur -eq 1){0}else{1}; Set-ItemProperty -Path $p -Name HideIcons -Type DWord -Value $next; Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 600; if(-not (Get-Process -Name explorer -ErrorAction SilentlyContinue)){Start-Process explorer.exe}";
            StartHiddenPs(cmd);
            ShowStatus("Iconos del escritorio alternados", _theme.Accent2);
        }

        private void TriggerMode(string modeArg, string label, string accentHex)
        {
            try
            {
                if (File.Exists(_modesScript))
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + _modesScript + "\" -Modo " + modeArg,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    Process.Start(psi);
                }
                ShowStatus("Modo " + label + " activado", accentHex);
            }
            catch { }
        }

        private void StartHiddenPs(string command)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -WindowStyle Hidden -Command \"" + command + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                Process.Start(psi);
            }
            catch { }
        }

        private void StartSafe(string fileName, string args)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = fileName, Arguments = args, UseShellExecute = true });
            }
            catch { }
        }

        private void ShowStatus(string message, string colorHex)
        {
            _statusText.Text = message;
            _statusText.Foreground = BrushFromHex(colorHex);
            _statusText.Visibility = Visibility.Visible;

            var hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            hideTimer.Tick += delegate
            {
                hideTimer.Stop();
                _statusText.Visibility = Visibility.Collapsed;
            };
            hideTimer.Start();
        }
    }

    public static class Program
    {
        private static Mutex _mutex;

        [STAThread]
        public static void Main()
        {
            bool createdNew;
            _mutex = new Mutex(true, "ZenHUD_SingleInstance_Mutex", out createdNew);
            if (!createdNew) return;

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Startup += delegate
            {
                double sx = 1.0, sy = 1.0;
                try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) { sx = g.DpiX / 96.0; sy = g.DpiY / 96.0; } } catch { }
                var screens = Forms.Screen.AllScreens;
                for (int i = 0; i < screens.Length; i++)
                {
                    var waPx = screens[i].WorkingArea;
                    var waDip = new Rect(waPx.Left / sx, waPx.Top / sy, waPx.Width / sx, waPx.Height / sy);
                    var win = new HudWindow(waDip, i, i == 0);
                    win.Show();
                }
            };
            app.Run();
        }
    }
}
