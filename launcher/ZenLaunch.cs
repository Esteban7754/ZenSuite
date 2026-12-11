using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;
using MediaColor = System.Windows.Media.Color;
using MediaBrush = System.Windows.Media.SolidColorBrush;
using IOPath = System.IO.Path;

namespace ZenLaunch
{
    public class LaunchTheme
    {
        public string Name { get; set; }
        public string BgTop { get; set; }
        public string BgBottom { get; set; }
        public string Border { get; set; }
        public string TextPrimary { get; set; }
        public string TextMuted { get; set; }
        public string Accent1 { get; set; }
        public string Accent2 { get; set; }
        public string Accent3 { get; set; }
        public string SelectBg { get; set; }
        public string HoverBg { get; set; }
        public string BadgeBg { get; set; }
        public string FooterBg { get; set; }
        public string Divider { get; set; }
    }

    public class LaunchItem
    {
        public string Key { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string Badge { get; set; }
        public string TargetPath { get; set; }
        public ImageSource Icon { get; set; }
        public string Glyph { get; set; }
        public Visibility HasIcon { get { return (Icon != null) ? Visibility.Visible : Visibility.Collapsed; } }
        public Visibility HasGlyph { get { return (Icon == null) ? Visibility.Visible : Visibility.Collapsed; } }
        public Action<bool> Execute { get; set; }
    }

    public class LauncherWindow : Window
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 9001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint VK_SPACE = 0x20;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool LockWorkStation();

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        private readonly List<LaunchTheme> _themes = new List<LaunchTheme>
        {
            new LaunchTheme
            {
                Name = "Obsidian",
                BgTop = "#F2141822", BgBottom = "#F50D1017", Border = "#33415C",
                TextPrimary = "#EDF2F7", TextMuted = "#8A95AC",
                Accent1 = "#89B4FA", Accent2 = "#74C7EC", Accent3 = "#CBA6F7",
                SelectBg = "#242E44", HoverBg = "#1C2436", BadgeBg = "#1B2334", FooterBg = "#121620", Divider = "#222A3B"
            },
            new LaunchTheme
            {
                Name = "Aurora",
                BgTop = "#F20F1E28", BgBottom = "#F5131124", Border = "#2B4F5C",
                TextPrimary = "#EBF9F7", TextMuted = "#84AAB3",
                Accent1 = "#2DD4BF", Accent2 = "#38BDF8", Accent3 = "#A78BFA",
                SelectBg = "#1B3544", HoverBg = "#162B38", BadgeBg = "#162A36", FooterBg = "#0E1A22", Divider = "#1F3745"
            },
            new LaunchTheme
            {
                Name = "Sakura Night",
                BgTop = "#F2211524", BgBottom = "#F5140E1A", Border = "#56335A",
                TextPrimary = "#FDF2F8", TextMuted = "#B695B8",
                Accent1 = "#F472B6", Accent2 = "#F9A8D4", Accent3 = "#C084FC",
                SelectBg = "#38223F", HoverBg = "#2C1B32", BadgeBg = "#2B1A31", FooterBg = "#19101D", Divider = "#3A2340"
            },
            new LaunchTheme
            {
                Name = "Amber Dusk",
                BgTop = "#F2221A15", BgBottom = "#F514110F", Border = "#5B412D",
                TextPrimary = "#FEF6EE", TextMuted = "#B8A08E",
                Accent1 = "#F59E0B", Accent2 = "#FB923C", Accent3 = "#FBBF24",
                SelectBg = "#3A2B20", HoverBg = "#2D221A", BadgeBg = "#2C2018", FooterBg = "#181310", Divider = "#3D2E22"
            },
            new LaunchTheme
            {
                Name = "Frosted Glass",
                BgTop = "#F0F4F7FC", BgBottom = "#F2E5ECF6", Border = "#C2CFE0",
                TextPrimary = "#1A2233", TextMuted = "#5B6880",
                Accent1 = "#2563EB", Accent2 = "#0EA5E9", Accent3 = "#7C3AED",
                SelectBg = "#D7E4F8", HoverBg = "#E4EDF9", BadgeBg = "#DCE6F5", FooterBg = "#E1E8F4", Divider = "#CBD6E6"
            }
        };

        private int _themeIndex = 0;
        private LaunchTheme _theme;

        private TextBox _searchBox;
        private TextBlock _placeholder;
        private ListBox _resultsList;
        private TextBlock _hintText;
        private Forms.NotifyIcon _trayIcon;
        private HwndSource _hwndSource;

        private List<LaunchItem> _indexedApps = new List<LaunchItem>();
        private List<LaunchItem> _systemCommands = new List<LaunchItem>();
        private Dictionary<string, int> _usageCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private CancellationTokenSource _fileSearchCts;
        private DateTime _lastShownUtc = DateTime.MinValue;
        private bool _isClosingApp = false;

        private readonly string _modesScript = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\modes.ps1";
        private readonly string _hudExe = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\hud\ZenHUD.exe";
        private readonly string _snapExe = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\snap\ZenSnap.exe";
        private readonly string _glassExe = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\glass\ZenGlass.exe";
        private readonly string _suiteExe = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\suite\ZenSuite.exe";
        private readonly string _syncThemeScript = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\sync-theme.ps1";
        private readonly string _themeFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\hud\hud_theme.txt";
        private readonly string _statsFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\launcher\launch_stats.txt";

        public LauncherWindow()
        {
            Title = "ZenLaunch";
            Width = 650;
            SizeToContent = SizeToContent.Height;
            MaxHeight = 540;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;

            _themeIndex = ReadSharedThemeIndex();
            _theme = _themes[_themeIndex];
            LoadUsageStats();
            BuildUi();
            BuildSystemCommands();
            IndexAppsAsync();
            SetupTrayIcon();

            SourceInitialized += OnSourceInitialized;
            Deactivated += OnWindowDeactivated;
            Closing += OnWindowClosing;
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

        private int ReadSharedThemeIndex()
        {
            try
            {
                if (File.Exists(_themeFile))
                {
                    int idx;
                    if (int.TryParse(File.ReadAllText(_themeFile).Trim(), out idx) && idx >= 0 && idx < _themes.Count)
                    {
                        return idx;
                    }
                }
            }
            catch { }
            return 0;
        }

        private void SyncThemeIfChanged()
        {
            int idx = ReadSharedThemeIndex();
            if (idx != _themeIndex)
            {
                _themeIndex = idx;
                _theme = _themes[_themeIndex];
                BuildUi();
            }
        }

        private void CycleTheme()
        {
            _themeIndex = (_themeIndex + 1) % _themes.Count;
            _theme = _themes[_themeIndex];
            try { File.WriteAllText(_themeFile, _themeIndex.ToString()); } catch { }
            if (File.Exists(_syncThemeScript))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + _syncThemeScript + "\" -ThemeIndex " + _themeIndex,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                }
                catch { }
            }
            BuildUi();
            ShowLauncher();
        }

        private void BuildUi()
        {
            var outer = new Border
            {
                Margin = new Thickness(18),
                Background = GradBrush(_theme.BgTop, _theme.BgBottom, 135),
                BorderBrush = BrushFromHex(_theme.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                ClipToBounds = true,
                Effect = new DropShadowEffect
                {
                    Color = MediaColor.FromRgb(0, 0, 0),
                    BlurRadius = 26,
                    ShadowDepth = 8,
                    Opacity = (_theme.Name == "Frosted Glass") ? 0.25 : 0.6
                }
            };

            var rootStack = new StackPanel();

            // Top gradient accent line matching ZenHUD
            rootStack.Children.Add(new Border
            {
                Height = 3,
                Background = GradBrush(_theme.Accent1, _theme.Accent3, 0)
            });

            // Search bar container
            var searchGrid = new Grid
            {
                Margin = new Thickness(18, 13, 18, 11)
            };
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var searchIcon = new TextBlock
            {
                Text = "⌕",
                Foreground = BrushFromHex(_theme.Accent1),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI Symbol"),
                FontSize = 19,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 1)
            };
            Grid.SetColumn(searchIcon, 0);
            searchGrid.Children.Add(searchIcon);

            var inputArea = new Grid();
            _placeholder = new TextBlock
            {
                Text = "Buscar apps, = calculo, f archivo, g/yt web, modo...",
                Foreground = BrushFromHex(_theme.TextMuted),
                Opacity = 0.65,
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 17,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };

            _searchBox = new TextBox
            {
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = BrushFromHex(_theme.TextPrimary),
                CaretBrush = BrushFromHex(_theme.Accent1),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 17,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(0)
            };
            _searchBox.TextChanged += OnSearchTextChanged;
            _searchBox.PreviewKeyDown += OnSearchPreviewKeyDown;

            inputArea.Children.Add(_placeholder);
            inputArea.Children.Add(_searchBox);
            Grid.SetColumn(inputArea, 1);
            searchGrid.Children.Add(inputArea);
            rootStack.Children.Add(searchGrid);

            // Divider
            rootStack.Children.Add(new Border
            {
                Height = 1,
                Background = BrushFromHex(_theme.Divider),
                Margin = new Thickness(14, 0, 14, 6)
            });

            // Results list
            _resultsList = new ListBox
            {
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                MaxHeight = 365,
                Margin = new Thickness(8, 0, 8, 6),
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(_resultsList, ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(_resultsList, ScrollBarVisibility.Auto);
            _resultsList.MouseDoubleClick += OnResultMouseClick;
            _resultsList.PreviewMouseLeftButtonUp += OnResultSingleClick;
            _resultsList.ItemContainerStyle = CreateItemContainerStyle();
            _resultsList.ItemTemplate = CreateItemTemplate();
            rootStack.Children.Add(_resultsList);

            // Footer hint bar
            var footer = new Border
            {
                Background = BrushFromHex(_theme.FooterBg),
                Padding = new Thickness(16, 7, 16, 7),
                BorderBrush = BrushFromHex(_theme.Divider),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };

            _hintText = new TextBlock
            {
                Text = "Ctrl+Espacio  |  Enter abrir  |  Shift+Enter carpeta  |  f archivo  |  g / yt web  |  = calc  |  tema (" + _theme.Name + ")",
                Foreground = BrushFromHex(_theme.TextMuted),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 10.8
            };
            footer.Child = _hintText;
            rootStack.Children.Add(footer);

            outer.Child = rootStack;
            Content = outer;
        }

        private Style CreateItemContainerStyle()
        {
            var style = new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 7, 10, 7)));
            style.Setters.Add(new Setter(Control.MarginProperty, new Thickness(2, 2, 2, 2)));
            style.Setters.Add(new Setter(Control.BackgroundProperty, System.Windows.Media.Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));

            var template = new ControlTemplate(typeof(ListBoxItem));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "ItemBorder";
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            borderFactory.AppendChild(presenter);
            template.VisualTree = borderFactory;

            var selectedTrigger = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
            selectedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, BrushFromHex(_theme.SelectBg), "ItemBorder"));
            template.Triggers.Add(selectedTrigger);

            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, BrushFromHex(_theme.HoverBg), "ItemBorder"));
            template.Triggers.Add(hoverTrigger);

            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        private DataTemplate CreateItemTemplate()
        {
            var template = new DataTemplate(typeof(LaunchItem));
            var grid = new FrameworkElementFactory(typeof(Grid));

            var col0 = new FrameworkElementFactory(typeof(ColumnDefinition));
            col0.SetValue(ColumnDefinition.WidthProperty, new GridLength(36));
            var col1 = new FrameworkElementFactory(typeof(ColumnDefinition));
            col1.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            var col2 = new FrameworkElementFactory(typeof(ColumnDefinition));
            col2.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
            grid.AppendChild(col0);
            grid.AppendChild(col1);
            grid.AppendChild(col2);

            // Column 0: Real app icon OR clean glyph badge
            var iconHost = new FrameworkElementFactory(typeof(Grid));
            iconHost.SetValue(Grid.ColumnProperty, 0);
            iconHost.SetValue(FrameworkElement.WidthProperty, 26.0);
            iconHost.SetValue(FrameworkElement.HeightProperty, 26.0);
            iconHost.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            iconHost.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var img = new FrameworkElementFactory(typeof(System.Windows.Controls.Image));
            img.SetBinding(System.Windows.Controls.Image.SourceProperty, new System.Windows.Data.Binding("Icon"));
            img.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("HasIcon"));
            img.SetValue(FrameworkElement.WidthProperty, 24.0);
            img.SetValue(FrameworkElement.HeightProperty, 24.0);
            RenderOptions.SetBitmapScalingMode(new System.Windows.Controls.Image(), BitmapScalingMode.HighQuality);

            var glyphBox = new FrameworkElementFactory(typeof(Border));
            glyphBox.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("HasGlyph"));
            glyphBox.SetValue(Border.BackgroundProperty, BrushFromHex(_theme.BadgeBg));
            glyphBox.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            glyphBox.SetValue(FrameworkElement.WidthProperty, 26.0);
            glyphBox.SetValue(FrameworkElement.HeightProperty, 26.0);

            var glyphText = new FrameworkElementFactory(typeof(TextBlock));
            glyphText.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Glyph"));
            glyphText.SetValue(TextBlock.ForegroundProperty, BrushFromHex(_theme.Accent1));
            glyphText.SetValue(TextBlock.FontSizeProperty, 13.0);
            glyphText.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            glyphText.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            glyphText.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            glyphBox.AppendChild(glyphText);

            iconHost.AppendChild(img);
            iconHost.AppendChild(glyphBox);

            // Column 1: Title + Subtitle
            var textStack = new FrameworkElementFactory(typeof(StackPanel));
            textStack.SetValue(Grid.ColumnProperty, 1);
            textStack.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var titleBlock = new FrameworkElementFactory(typeof(TextBlock));
            titleBlock.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Title"));
            titleBlock.SetValue(TextBlock.ForegroundProperty, BrushFromHex(_theme.TextPrimary));
            titleBlock.SetValue(TextBlock.FontSizeProperty, 13.8);
            titleBlock.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            titleBlock.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);

            var subBlock = new FrameworkElementFactory(typeof(TextBlock));
            subBlock.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Subtitle"));
            subBlock.SetValue(TextBlock.ForegroundProperty, BrushFromHex(_theme.TextMuted));
            subBlock.SetValue(TextBlock.FontSizeProperty, 11.2);
            subBlock.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);

            textStack.AppendChild(titleBlock);
            textStack.AppendChild(subBlock);

            // Column 2: Badge
            var badgeBorder = new FrameworkElementFactory(typeof(Border));
            badgeBorder.SetValue(Grid.ColumnProperty, 2);
            badgeBorder.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            badgeBorder.SetValue(FrameworkElement.MarginProperty, new Thickness(12, 0, 0, 0));
            badgeBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            badgeBorder.SetValue(Border.PaddingProperty, new Thickness(7, 2, 7, 2));
            badgeBorder.SetValue(Border.BackgroundProperty, BrushFromHex(_theme.BadgeBg));

            var badgeText = new FrameworkElementFactory(typeof(TextBlock));
            badgeText.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Badge"));
            badgeText.SetValue(TextBlock.ForegroundProperty, BrushFromHex(_theme.Accent1));
            badgeText.SetValue(TextBlock.FontSizeProperty, 9.8);
            badgeText.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            badgeBorder.AppendChild(badgeText);

            grid.AppendChild(iconHost);
            grid.AppendChild(textStack);
            grid.AppendChild(badgeBorder);

            template.VisualTree = grid;
            return template;
        }

        private void BuildSystemCommands()
        {
            _systemCommands = new List<LaunchItem>
            {
                new LaunchItem
                {
                    Key = "cmd:modo-estudio", Title = "Modo Estudio", Glyph = "✦",
                    Subtitle = "Cierra distracciones de gaming (Steam, Riot, Blitz, Discord)",
                    Badge = "MODO", Execute = delegate(bool shift) { RunMode("estudio"); }
                },
                new LaunchItem
                {
                    Key = "cmd:modo-gaming", Title = "Modo Gaming", Glyph = "▶",
                    Subtitle = "Cierra Docker/Ollama y abre Steam + Discord",
                    Badge = "MODO", Execute = delegate(bool shift) { RunMode("gaming"); }
                },
                new LaunchItem
                {
                    Key = "cmd:modo-limpio", Title = "Modo Limpio", Glyph = "◌",
                    Subtitle = "Cierra apps pesadas en segundo plano para liberar RAM",
                    Badge = "MODO", Execute = delegate(bool shift) { RunMode("limpio"); }
                },
                new LaunchItem
                {
                    Key = "cmd:hud", Title = "Abrir ZenHUD", Glyph = "◫",
                    Subtitle = "Widget minimalista de escritorio (CPU, GPU, Focus, Tareas)",
                    Badge = "ZEN", Execute = delegate(bool shift) { if (File.Exists(_hudExe)) StartSafe(_hudExe, ""); }
                },
                new LaunchItem
                {
                    Key = "cmd:snap", Title = "Abrir ZenSnap + ZenClip", Glyph = "⊞",
                    Subtitle = "Organizador de ventanas (Ctrl+Alt+Flechas), Always on Top y Portapapeles",
                    Badge = "ZEN", Execute = delegate(bool shift) { if (File.Exists(_snapExe)) StartSafe(_snapExe, ""); }
                },
                new LaunchItem
                {
                    Key = "cmd:glass", Title = "Abrir ZenGlass (Widgets Liquid Glass)", Glyph = "◈",
                    Subtitle = "Pildora superior, Calendario y Now Playing",
                    Badge = "ZEN", Execute = delegate(bool shift) { if (File.Exists(_glassExe)) StartSafe(_glassExe, ""); }
                },
                new LaunchItem
                {
                    Key = "cmd:suite", Title = "Abrir ZenSuite (Centro de Control)", Glyph = "✦",
                    Subtitle = "Gestiona todos los modulos, temas, autoarranque y Auto-Gaming",
                    Badge = "ZEN", Execute = delegate(bool shift) { if (File.Exists(_suiteExe)) StartSafe(_suiteExe, ""); }
                },
                new LaunchItem
                {
                    Key = "cmd:color", Title = "Color Picker (#HEX en pantalla)", Glyph = "◉",
                    Subtitle = "Haz clic en cualquier pixel de tu pantalla para copiar su color #HEX",
                    Badge = "UTIL", Execute = delegate(bool shift) { PickScreenColor(); }
                },
                new LaunchItem
                {
                    Key = "cmd:pass", Title = "Generar contraseña segura (16 chars)", Glyph = "⚿",
                    Subtitle = "Genera una contraseña aleatoria y la copia al portapapeles",
                    Badge = "UTIL", Execute = delegate(bool shift) { GeneratePassword(); }
                },
                new LaunchItem
                {
                    Key = "cmd:ip", Title = "Copiar mi IP local", Glyph = "◎",
                    Subtitle = "Obtiene tu direccion IPv4 local y la copia al portapapeles",
                    Badge = "UTIL", Execute = delegate(bool shift) { CopyLocalIp(); }
                },
                new LaunchItem
                {
                    Key = "cmd:tema", Title = "Cambiar tema visual", Glyph = "◐",
                    Subtitle = "Cambia entre Obsidian, Aurora, Sakura Night, Amber Dusk y Frosted Glass",
                    Badge = "ZEN", Execute = delegate(bool shift) { CycleTheme(); }
                },
                new LaunchItem
                {
                    Key = "cmd:terminal", Title = "Windows Terminal", Glyph = ">_",
                    Subtitle = "Abrir terminal minimalista",
                    Badge = "SISTEMA", Execute = delegate(bool shift) { StartSafe("wt.exe", ""); }
                },
                new LaunchItem
                {
                    Key = "cmd:iconos-ocultar", Title = "Ocultar iconos del escritorio", Glyph = "⊞",
                    Subtitle = "Deja el escritorio 100% limpio",
                    Badge = "SISTEMA", Execute = delegate(bool shift) { SetDesktopIcons(true); }
                },
                new LaunchItem
                {
                    Key = "cmd:iconos-mostrar", Title = "Mostrar iconos del escritorio", Glyph = "⊞",
                    Subtitle = "Vuelve a mostrar los iconos del escritorio",
                    Badge = "SISTEMA", Execute = delegate(bool shift) { SetDesktopIcons(false); }
                },
                new LaunchItem
                {
                    Key = "cmd:bloquear", Title = "Bloquear PC", Glyph = "⚿",
                    Subtitle = "Bloquea la sesion de Windows al instante",
                    Badge = "SISTEMA", Execute = delegate(bool shift) { LockWorkStation(); }
                },
                new LaunchItem
                {
                    Key = "cmd:suspender", Title = "Suspender equipo", Glyph = "☾",
                    Subtitle = "Pone Windows en modo suspension",
                    Badge = "SISTEMA", Execute = delegate(bool shift) { Forms.Application.SetSuspendState(Forms.PowerState.Suspend, false, false); }
                },
                new LaunchItem
                {
                    Key = "cmd:config", Title = "Configuracion de Windows", Glyph = "⚙",
                    Subtitle = "Abrir ms-settings",
                    Badge = "SISTEMA", Execute = delegate(bool shift) { StartSafe("ms-settings:", ""); }
                },
                new LaunchItem
                {
                    Key = "cmd:reindex", Title = "Reindexar aplicaciones", Glyph = "↺",
                    Subtitle = "Actualiza la lista e iconos de apps instaladas",
                    Badge = "ZEN", Execute = delegate(bool shift) { IndexAppsAsync(); }
                }
            };
        }

        private ImageSource ExtractIconSafe(string path)
        {
            try
            {
                using (var sysIcon = System.Drawing.Icon.ExtractAssociatedIcon(path))
                {
                    if (sysIcon == null) return null;
                    var bmpSource = Imaging.CreateBitmapSourceFromHIcon(
                        sysIcon.Handle,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromWidthAndHeight(32, 32));
                    bmpSource.Freeze();
                    return bmpSource;
                }
            }
            catch
            {
                return null;
            }
        }

        private void IndexAppsAsync()
        {
            Task.Run(delegate
            {
                var found = new Dictionary<string, LaunchItem>(StringComparer.OrdinalIgnoreCase);
                var dirs = new string[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                    Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
                };

                foreach (var dir in dirs)
                {
                    if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                    try
                    {
                        var files = Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories)
                            .Where(delegate(string f)
                            {
                                var ext = IOPath.GetExtension(f).ToLowerInvariant();
                                return ext == ".lnk" || ext == ".url";
                            });

                        foreach (var file in files)
                        {
                            var name = IOPath.GetFileNameWithoutExtension(file);
                            if (string.IsNullOrWhiteSpace(name)) continue;
                            string lowerName = name.ToLowerInvariant();
                            if (lowerName.Contains("uninstall") || lowerName.Contains("desinstalar")) continue;
                            if (!found.ContainsKey(name))
                            {
                                var capturedPath = file;
                                var icon = ExtractIconSafe(capturedPath);
                                found[name] = new LaunchItem
                                {
                                    Key = "app:" + name,
                                    Title = name,
                                    Subtitle = capturedPath,
                                    Badge = "APP",
                                    Glyph = "◆",
                                    Icon = icon,
                                    TargetPath = capturedPath,
                                    Execute = delegate(bool shift)
                                    {
                                        if (shift) StartSafe("explorer.exe", "/select,\"" + capturedPath + "\"");
                                        else StartSafe(capturedPath, "");
                                    }
                                };
                            }
                        }
                    }
                    catch { }
                }

                var sorted = found.Values.OrderBy(delegate(LaunchItem x) { return x.Title; }).ToList();
                Dispatcher.Invoke(delegate
                {
                    _indexedApps = sorted;
                    if (IsVisible) RefreshResults(_searchBox.Text);
                });
            });
        }

        private void LoadUsageStats()
        {
            _usageCounts.Clear();
            try
            {
                if (File.Exists(_statsFile))
                {
                    foreach (var line in File.ReadAllLines(_statsFile))
                    {
                        int sep = line.LastIndexOf('|');
                        if (sep > 0)
                        {
                            string key = line.Substring(0, sep);
                            int count;
                            if (int.TryParse(line.Substring(sep + 1), out count))
                            {
                                _usageCounts[key] = count;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private void RecordUsage(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            int cur;
            _usageCounts.TryGetValue(key, out cur);
            _usageCounts[key] = cur + 1;
            try
            {
                var lines = _usageCounts.Select(delegate(KeyValuePair<string, int> kv) { return kv.Key + "|" + kv.Value; }).ToArray();
                File.WriteAllLines(_statsFile, lines);
            }
            catch { }
        }

        private int GetUsageBoost(string key)
        {
            if (string.IsNullOrEmpty(key)) return 0;
            int count;
            if (_usageCounts.TryGetValue(key, out count))
            {
                return Math.Min(40, count * 5);
            }
            return 0;
        }

        private int FuzzyScore(string target, string query)
        {
            if (string.IsNullOrEmpty(target) || string.IsNullOrEmpty(query)) return -1;
            if (target == query) return 120;
            if (target.StartsWith(query)) return 95;
            if (target.Contains(query)) return 70;

            // Acronym / subsequence match (e.g., "wt" -> "windows terminal", "zh" -> "zenhud")
            int qi = 0;
            int score = 35;
            bool prevMatch = false;
            for (int ti = 0; ti < target.Length && qi < query.Length; ti++)
            {
                if (target[ti] == query[qi])
                {
                    if (ti == 0 || target[ti - 1] == ' ' || target[ti - 1] == '-' || target[ti - 1] == '_') score += 8;
                    if (prevMatch) score += 4;
                    qi++;
                    prevMatch = true;
                }
                else
                {
                    prevMatch = false;
                }
            }
            return (qi == query.Length) ? score : -1;
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon();
            _trayIcon.Icon = SystemIcons.Application;
            _trayIcon.Text = "ZenLaunch (Ctrl + Espacio)";
            _trayIcon.Visible = true;

            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Abrir ZenLaunch (Ctrl+Espacio)", null, delegate { Dispatcher.Invoke(ShowLauncher); });
            menu.Items.Add("Cambiar tema", null, delegate { Dispatcher.Invoke(CycleTheme); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Modo Estudio", null, delegate { RunMode("estudio"); });
            menu.Items.Add("Modo Gaming", null, delegate { RunMode("gaming"); });
            menu.Items.Add("Modo Limpio", null, delegate { RunMode("limpio"); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Reindexar apps", null, delegate { IndexAppsAsync(); });
            menu.Items.Add("Salir", null, delegate
            {
                _isClosingApp = true;
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                Dispatcher.Invoke(delegate { Application.Current.Shutdown(); });
            });

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += delegate { Dispatcher.Invoke(ShowLauncher); };
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var helper = new WindowInteropHelper(this);
            _hwndSource = HwndSource.FromHwnd(helper.Handle);
            _hwndSource.AddHook(WndProc);
            RegisterHotKey(helper.Handle, HOTKEY_ID, MOD_CONTROL, VK_SPACE);
            PositionWindow();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
            {
                if (IsVisible) HideLauncher();
                else ShowLauncher();
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void PositionWindow()
        {
            double sx = 1.0, sy = 1.0;
            try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) { sx = g.DpiX / 96.0; sy = g.DpiY / 96.0; } } catch { }
            var waPx = Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
            double waLeft = waPx.Left / sx;
            double waTop = waPx.Top / sy;
            double waWidth = waPx.Width / sx;
            double waHeight = waPx.Height / sy;
            Left = (waWidth - Width) / 2.0 + waLeft;
            Top = waTop + waHeight * 0.17;
        }

        public void ShowLauncher()
        {
            SyncThemeIfChanged();
            _lastShownUtc = DateTime.UtcNow;
            PositionWindow();
            _searchBox.Text = "";
            RefreshResults("");

            Show();
            WindowState = WindowState.Normal;
            Topmost = false;
            Topmost = true;

            var helper = new WindowInteropHelper(this);
            IntPtr hWnd = helper.Handle;
            IntPtr fgWnd = GetForegroundWindow();
            uint dummyPid;
            uint fgThread = (fgWnd != IntPtr.Zero) ? GetWindowThreadProcessId(fgWnd, out dummyPid) : 0;
            uint curThread = GetCurrentThreadId();

            if (fgThread != 0 && fgThread != curThread)
            {
                AttachThreadInput(fgThread, curThread, true);
                BringWindowToTop(hWnd);
                SetForegroundWindow(hWnd);
                AttachThreadInput(fgThread, curThread, false);
            }
            else
            {
                BringWindowToTop(hWnd);
                SetForegroundWindow(hWnd);
            }

            Activate();
            _searchBox.Focus();
            Keyboard.Focus(_searchBox);
        }

        private void HideLauncher()
        {
            Hide();
        }

        private void OnWindowDeactivated(object sender, EventArgs e)
        {
            if ((DateTime.UtcNow - _lastShownUtc).TotalMilliseconds < 350) return;
            if (IsVisible) HideLauncher();
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_isClosingApp)
            {
                e.Cancel = true;
                HideLauncher();
                return;
            }
            if (_hwndSource != null)
            {
                UnregisterHotKey(_hwndSource.Handle, HOTKEY_ID);
                _hwndSource.RemoveHook(WndProc);
            }
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            _placeholder.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            RefreshResults(_searchBox.Text);
        }

        private void OnSearchPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                HideLauncher();
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                if (_resultsList.Items.Count > 0)
                {
                    int next = _resultsList.SelectedIndex + 1;
                    if (next >= _resultsList.Items.Count) next = 0;
                    _resultsList.SelectedIndex = next;
                    _resultsList.ScrollIntoView(_resultsList.SelectedItem);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                if (_resultsList.Items.Count > 0)
                {
                    int prev = _resultsList.SelectedIndex - 1;
                    if (prev < 0) prev = _resultsList.Items.Count - 1;
                    _resultsList.SelectedIndex = prev;
                    _resultsList.ScrollIntoView(_resultsList.SelectedItem);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
                ExecuteSelected(shift);
                e.Handled = true;
            }
        }

        private void OnResultSingleClick(object sender, MouseButtonEventArgs e)
        {
            _searchBox.Focus();
        }

        private void OnResultMouseClick(object sender, MouseButtonEventArgs e)
        {
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
            ExecuteSelected(shift);
        }

        private void ExecuteSelected(bool shift)
        {
            var item = _resultsList.SelectedItem as LaunchItem;
            if (item == null && _resultsList.Items.Count > 0)
            {
                item = _resultsList.Items[0] as LaunchItem;
            }
            if (item != null && item.Execute != null)
            {
                RecordUsage(item.Key);
                if (item.Key != "cmd:tema") HideLauncher();
                item.Execute(shift);
            }
        }

        private void RefreshResults(string rawQuery)
        {
            if (_fileSearchCts != null)
            {
                _fileSearchCts.Cancel();
                _fileSearchCts = null;
            }

            string q = (rawQuery ?? "").Trim();
            var results = new List<LaunchItem>();

            if (string.IsNullOrEmpty(q))
            {
                // Show most-used items first, then top system commands
                var topUsed = _systemCommands.Concat(_indexedApps)
                    .Where(delegate(LaunchItem x) { return GetUsageBoost(x.Key) > 0; })
                    .OrderByDescending(delegate(LaunchItem x) { return GetUsageBoost(x.Key); })
                    .Take(4)
                    .ToList();

                results.AddRange(topUsed);
                foreach (var cmd in _systemCommands)
                {
                    if (results.Count >= 7) break;
                    if (!results.Contains(cmd)) results.Add(cmd);
                }
                BindResults(results);
                return;
            }

            // Run PowerShell command: "> cmd"
            if (q.StartsWith(">"))
            {
                string cmd = q.Substring(1).Trim();
                if (!string.IsNullOrEmpty(cmd))
                {
                    results.Add(new LaunchItem
                    {
                        Title = "Ejecutar en Terminal: " + cmd,
                        Subtitle = "Abre PowerShell y ejecuta el comando",
                        Badge = "CMD",
                        Glyph = ">_",
                        Execute = delegate(bool shift)
                        {
                            StartSafe("wt.exe", "powershell.exe -NoExit -Command \"" + cmd.Replace("\"", "\\\"") + "\"");
                        }
                    });
                }
                BindResults(results);
                return;
            }

            // Kill running process: "kill <name>"
            if (q.StartsWith("kill ", StringComparison.OrdinalIgnoreCase))
            {
                string term = q.Substring(5).Trim().ToLowerInvariant();
                if (term.Length >= 2)
                {
                    var procs = Process.GetProcesses()
                        .Where(delegate(Process p) { return p.ProcessName.ToLowerInvariant().Contains(term); })
                        .GroupBy(delegate(Process p) { return p.ProcessName; })
                        .Take(8);
                    foreach (var grp in procs)
                    {
                        string pName = grp.Key;
                        int count = grp.Count();
                        results.Add(new LaunchItem
                        {
                            Title = "Cerrar proceso: " + pName,
                            Subtitle = count + " instancia(s) activa(s) — Enter para forzar cierre",
                            Badge = "KILL",
                            Glyph = "✕",
                            Execute = delegate(bool shift)
                            {
                                foreach (var pr in Process.GetProcessesByName(pName))
                                {
                                    try { pr.Kill(); } catch { }
                                }
                            }
                        });
                    }
                }
                if (results.Count == 0)
                {
                    results.Add(new LaunchItem { Title = "Escribe el nombre del proceso a cerrar...", Subtitle = "Ejemplo: kill discord", Badge = "KILL", Glyph = "✕" });
                }
                BindResults(results);
                return;
            }

            // YouTube search: "yt ..."
            if (q.StartsWith("yt ", StringComparison.OrdinalIgnoreCase))
            {
                string term = q.Substring(3).Trim();
                if (!string.IsNullOrEmpty(term))
                {
                    results.Add(new LaunchItem
                    {
                        Title = "Buscar en YouTube: " + term,
                        Subtitle = "Abre YouTube en tu navegador",
                        Badge = "YOUTUBE",
                        Glyph = "▶",
                        Execute = delegate(bool shift)
                        {
                            StartSafe("https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(term), "");
                        }
                    });
                }
                BindResults(results);
                return;
            }

            // Google search: "web ..." or "g ..."
            if (q.StartsWith("web ", StringComparison.OrdinalIgnoreCase) || q.StartsWith("g ", StringComparison.OrdinalIgnoreCase))
            {
                int idx = q.IndexOf(' ');
                string term = q.Substring(idx + 1).Trim();
                if (!string.IsNullOrEmpty(term))
                {
                    results.Add(new LaunchItem
                    {
                        Title = "Buscar en Google: " + term,
                        Subtitle = "Abre el navegador predeterminado",
                        Badge = "WEB",
                        Glyph = "◎",
                        Execute = delegate(bool shift)
                        {
                            StartSafe("https://www.google.com/search?q=" + Uri.EscapeDataString(term), "");
                        }
                    });
                }
                BindResults(results);
                return;
            }

            // File search: "f <term>"
            if (q.StartsWith("f ", StringComparison.OrdinalIgnoreCase))
            {
                string term = q.Substring(2).Trim();
                if (term.Length < 2)
                {
                    results.Add(new LaunchItem
                    {
                        Title = "Escribe al menos 2 letras para buscar archivos...",
                        Subtitle = "Busca en Escritorio, Documentos, Descargas y OneDrive",
                        Badge = "ARCHIVO",
                        Glyph = "▤"
                    });
                    BindResults(results);
                    return;
                }
                StartFileSearch(term);
                return;
            }

            // Calculator: "= expr" or pure math expression
            string mathExpr = null;
            if (q.StartsWith("=")) mathExpr = q.Substring(1).Trim();
            else if (Regex.IsMatch(q, @"^[0-9\.\,\(\)\s\+\-\*\/\%]+$") && Regex.IsMatch(q, @"[\+\-\*\/\%]")) mathExpr = q;

            if (!string.IsNullOrEmpty(mathExpr))
            {
                string calcResult = TryEvaluateMath(mathExpr);
                if (calcResult != null)
                {
                    results.Add(new LaunchItem
                    {
                        Title = "= " + calcResult,
                        Subtitle = "Pulsa Enter para copiar al portapapeles (" + mathExpr + ")",
                        Badge = "CALC",
                        Glyph = "=",
                        Execute = delegate(bool shift)
                        {
                            try { Clipboard.SetText(calcResult); } catch { }
                        }
                    });
                }
            }

            // Fuzzy + frequency matching
            string lower = q.ToLowerInvariant();
            var all = _systemCommands.Concat(_indexedApps);
            var scored = new List<Tuple<int, LaunchItem>>();

            foreach (var item in all)
            {
                string t = item.Title.ToLowerInvariant();
                string s = (item.Subtitle ?? "").ToLowerInvariant();
                int score = FuzzyScore(t, lower);
                if (score < 0 && s.Contains(lower)) score = 20;

                if (score > 0)
                {
                    score += GetUsageBoost(item.Key);
                    if (item.Badge == "MODO" || item.Badge == "ZEN") score += 8;
                    scored.Add(Tuple.Create(score, item));
                }
            }

            foreach (var pair in scored.OrderByDescending(delegate(Tuple<int, LaunchItem> x) { return x.Item1; }).Take(8))
            {
                results.Add(pair.Item2);
            }

            if (results.Count == 0)
            {
                results.Add(new LaunchItem
                {
                    Title = "Buscar en Google: " + q,
                    Subtitle = "Sin coincidencias locales",
                    Badge = "WEB",
                    Glyph = "◎",
                    Execute = delegate(bool shift)
                    {
                        StartSafe("https://www.google.com/search?q=" + Uri.EscapeDataString(q), "");
                    }
                });
            }

            BindResults(results);
        }

        private void StartFileSearch(string term)
        {
            _fileSearchCts = new CancellationTokenSource();
            var token = _fileSearchCts.Token;

            BindResults(new List<LaunchItem>
            {
                new LaunchItem
                {
                    Title = "Buscando \"" + term + "\"...",
                    Subtitle = "Escritorio, Documentos y Descargas",
                    Badge = "ARCHIVO",
                    Glyph = "▤"
                }
            });

            Task.Run(delegate
            {
                var matches = new List<LaunchItem>();
                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                var roots = new string[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    IOPath.Combine(userProfile, "Downloads"),
                    IOPath.Combine(userProfile, "OneDrive", "Documentos"),
                    IOPath.Combine(userProfile, "OneDrive", "Escritorio")
                }.Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists).ToArray();

                string lower = term.ToLowerInvariant();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var root in roots)
                {
                    if (token.IsCancellationRequested || matches.Count >= 10) break;
                    SearchDirectorySafe(root, lower, 3, matches, seen, token);
                }

                if (token.IsCancellationRequested) return;

                Dispatcher.Invoke(delegate
                {
                    if (token.IsCancellationRequested) return;
                    if (matches.Count == 0)
                    {
                        matches.Add(new LaunchItem
                        {
                            Title = "Sin archivos para \"" + term + "\"",
                            Subtitle = "Prueba con otro nombre",
                            Badge = "ARCHIVO",
                            Glyph = "▤"
                        });
                    }
                    BindResults(matches);
                });
            }, token);
        }

        private void SearchDirectorySafe(string dir, string lowerTerm, int depth, List<LaunchItem> matches, HashSet<string> seen, CancellationToken token)
        {
            if (depth < 0 || token.IsCancellationRequested || matches.Count >= 10) return;
            try
            {
                foreach (var file in Directory.EnumerateFiles(dir))
                {
                    if (token.IsCancellationRequested || matches.Count >= 10) return;
                    string name = IOPath.GetFileName(file);
                    if (name.ToLowerInvariant().Contains(lowerTerm) && seen.Add(file))
                    {
                        var captured = file;
                        var icon = ExtractIconSafe(captured);
                        matches.Add(new LaunchItem
                        {
                            Title = name,
                            Subtitle = captured + "  (Shift+Enter: carpeta)",
                            Badge = "ARCHIVO",
                            Glyph = "▤",
                            Icon = icon,
                            TargetPath = captured,
                            Execute = delegate(bool shift)
                            {
                                if (shift) StartSafe("explorer.exe", "/select,\"" + captured + "\"");
                                else StartSafe(captured, "");
                            }
                        });
                    }
                }
                if (depth > 0)
                {
                    foreach (var sub in Directory.EnumerateDirectories(dir))
                    {
                        if (token.IsCancellationRequested || matches.Count >= 10) return;
                        string folderName = IOPath.GetFileName(sub);
                        if (folderName.StartsWith(".") || folderName.Equals("node_modules", StringComparison.OrdinalIgnoreCase)) continue;
                        SearchDirectorySafe(sub, lowerTerm, depth - 1, matches, seen, token);
                    }
                }
            }
            catch { }
        }

        private void BindResults(List<LaunchItem> items)
        {
            _resultsList.ItemsSource = items;
            if (items.Count > 0) _resultsList.SelectedIndex = 0;
        }

        private string TryEvaluateMath(string expr)
        {
            try
            {
                string clean = expr.Replace(",", ".");
                var dt = new DataTable();
                var val = dt.Compute(clean, "");
                if (val == null || val == DBNull.Value) return null;
                double d = Convert.ToDouble(val);
                if (double.IsInfinity(d) || double.IsNaN(d)) return null;
                return Math.Round(d, 6).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            catch { return null; }
        }

        private void RunMode(string modeName)
        {
            if (File.Exists(_modesScript))
            {
                StartSafe("powershell.exe", "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + _modesScript + "\" -Modo " + modeName);
            }
        }

        private void SetDesktopIcons(bool hide)
        {
            string val = hide ? "1" : "0";
            string cmd = "Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced' -Name 'HideIcons' -Type DWord -Value " + val + "; Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 600; if (-not (Get-Process -Name explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe }";
            StartSafe("powershell.exe", "-NoProfile -WindowStyle Hidden -Command \"" + cmd + "\"");
        }

        private void GeneratePassword()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%&*?";
            var rng = new System.Security.Cryptography.RNGCryptoServiceProvider();
            var bytes = new byte[16];
            rng.GetBytes(bytes);
            var sb = new System.Text.StringBuilder(16);
            for (int i = 0; i < 16; i++) sb.Append(chars[bytes[i] % chars.Length]);
            try { Clipboard.SetText(sb.ToString()); } catch { }
        }

        private void CopyLocalIp()
        {
            try
            {
                var host = System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    {
                        Clipboard.SetText(ip.ToString());
                        return;
                    }
                }
            }
            catch { }
        }

        private void PickScreenColor()
        {
            var overlay = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = new MediaBrush(MediaColor.FromArgb(1, 0, 0, 0)),
                Topmost = true,
                ShowInTaskbar = false,
                Left = SystemParameters.VirtualScreenLeft,
                Top = SystemParameters.VirtualScreenTop,
                Width = SystemParameters.VirtualScreenWidth,
                Height = SystemParameters.VirtualScreenHeight,
                Cursor = Cursors.Cross
            };
            overlay.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) overlay.Close();
            };
            overlay.MouseLeftButtonDown += delegate
            {
                var pt = Forms.Cursor.Position;
                overlay.Close();
                try
                {
                    using (var bmp = new Bitmap(1, 1))
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.CopyFromScreen(pt.X, pt.Y, 0, 0, new System.Drawing.Size(1, 1));
                        var c = bmp.GetPixel(0, 0);
                        string hex = string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
                        Clipboard.SetText(hex);
                    }
                }
                catch { }
            };
            overlay.Show();
        }

        private void StartSafe(string fileName, string args)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = fileName, Arguments = args, UseShellExecute = true });
            }
            catch { }
        }
    }

    public static class Program
    {
        private static Mutex _mutex;

        [STAThread]
        public static void Main(string[] args)
        {
            bool createdNew;
            _mutex = new Mutex(true, "ZenLaunch_SingleInstance_Mutex", out createdNew);
            if (!createdNew) return;

            bool silent = (args != null && args.Any(delegate(string a) { return a.Equals("--silent", StringComparison.OrdinalIgnoreCase); }));

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Startup += delegate
            {
                var win = new LauncherWindow();
                if (silent)
                {
                    new WindowInteropHelper(win).EnsureHandle();
                }
                else
                {
                    win.ShowLauncher();
                }
            };
            app.Run();
        }
    }
}
