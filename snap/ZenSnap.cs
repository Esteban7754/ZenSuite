using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using MediaColor = System.Windows.Media.Color;
using MediaBrush = System.Windows.Media.SolidColorBrush;

namespace ZenSnap
{
    public class ClipEntry
    {
        public string Text { get; set; }
        public string Preview { get; set; }
        public bool Pinned { get; set; }
        public string Badge { get { return Pinned ? "FIJO" : "TEXTO"; } }
    }

    public class SnapHostWindow : Window
    {
        private const int WM_HOTKEY = 0x0312;
        private const int WM_CLIPBOARDUPDATE = 0x031D;

        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;

        private const int HK_LEFT = 8101;
        private const int HK_RIGHT = 8102;
        private const int HK_UP = 8103;
        private const int HK_DOWN = 8104;
        private const int HK_THIRD1 = 8105;
        private const int HK_THIRD2 = 8106;
        private const int HK_THIRD3 = 8107;
        private const int HK_TOPMOST = 8108;
        private const int HK_CLIP = 8109;

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int SW_RESTORE = 9;
        private const int SW_MAXIMIZE = 3;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_NOZORDER = 0x0004;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool AddClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hWnd);

        private HwndSource _hwndSource;
        private Forms.NotifyIcon _trayIcon;
        private ListBox _clipList;
        private TextBlock _clipHeader;
        private bool _isClosingApp = false;
        private DateTime _lastShownUtc = DateTime.MinValue;
        private IntPtr _prevForeground = IntPtr.Zero;

        private List<ClipEntry> _history = new List<ClipEntry>();
        private List<string> _pinnedTexts = new List<string>();
        private DispatcherTimer _gameWatchTimer;
        private bool _autoGamingActive = false;

        private readonly string _pinsFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\snap\clip_pins.txt";
        private readonly string _themeFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\hud\hud_theme.txt";
        private readonly string _autoGameFlag = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\autogaming.flag";

        private readonly string[] _gameProcesses = new string[]
        {
            "VALORANT-Win64-Shipping", "League of Legends", "cs2", "GTA5",
            "eldenring", "Cyberpunk2077", "FortniteClient-Win64-Shipping",
            "RocketLeague", "r5apex", "Overwatch", "Minecraft.Windows",
            "baldursgate3", "helldivers2", "witcher3", "RDR2"
        };

        public SnapHostWindow()
        {
            Title = "ZenClip";
            Width = 540;
            SizeToContent = SizeToContent.Height;
            MaxHeight = 460;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;

            LoadPins();
            BuildClipUi();
            SetupTrayIcon();

            SourceInitialized += OnSourceInitialized;
            Deactivated += OnDeactivated;
            Closing += OnClosing;

            _gameWatchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
            _gameWatchTimer.Tick += delegate { CheckAutoGaming(); };
            _gameWatchTimer.Start();
        }

        private static MediaColor ColorFromHex(string hex)
        {
            return (MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        }

        private static MediaBrush BrushFromHex(string hex)
        {
            return new MediaBrush(ColorFromHex(hex));
        }

        private void GetThemeColors(out string bg, out string border, out string text, out string muted, out string accent, out string sel)
        {
            int idx = 0;
            try
            {
                if (File.Exists(_themeFile)) int.TryParse(File.ReadAllText(_themeFile).Trim(), out idx);
            }
            catch { }

            switch (idx)
            {
                case 1: bg = "#F20F1E28"; border = "#2B4F5C"; text = "#EBF9F7"; muted = "#84AAB3"; accent = "#2DD4BF"; sel = "#1B3544"; break;
                case 2: bg = "#F2211524"; border = "#56335A"; text = "#FDF2F8"; muted = "#B695B8"; accent = "#F472B6"; sel = "#38223F"; break;
                case 3: bg = "#F2221A15"; border = "#5B412D"; text = "#FEF6EE"; muted = "#B8A08E"; accent = "#F59E0B"; sel = "#3A2B20"; break;
                case 4: bg = "#F2F4F7FC"; border = "#C2CFE0"; text = "#1A2233"; muted = "#5B6880"; accent = "#2563EB"; sel = "#D7E4F8"; break;
                default: bg = "#F2141822"; border = "#33415C"; text = "#EDF2F7"; muted = "#8A95AC"; accent = "#89B4FA"; sel = "#242E44"; break;
            }
        }

        private void BuildClipUi()
        {
            string bg, border, text, muted, accent, sel;
            GetThemeColors(out bg, out border, out text, out muted, out accent, out sel);

            var card = new Border
            {
                Margin = new Thickness(16),
                Background = BrushFromHex(bg),
                BorderBrush = BrushFromHex(border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                ClipToBounds = true,
                Effect = new DropShadowEffect { Color = MediaColor.FromRgb(0, 0, 0), BlurRadius = 22, ShadowDepth = 6, Opacity = 0.5 }
            };

            var stack = new StackPanel();
            stack.Children.Add(new Border { Height = 3, Background = BrushFromHex(accent) });

            var headGrid = new Grid { Margin = new Thickness(16, 11, 16, 8) };
            _clipHeader = new TextBlock
            {
                Text = "ZenClip — Portapapeles (Enter copiar | P fijar | Esc cerrar)",
                Foreground = BrushFromHex(accent),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            headGrid.Children.Add(_clipHeader);
            stack.Children.Add(headGrid);

            _clipList = new ListBox
            {
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                MaxHeight = 340,
                Margin = new Thickness(8, 0, 8, 10),
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(_clipList, ScrollBarVisibility.Disabled);
            _clipList.PreviewKeyDown += OnClipKeyDown;
            _clipList.MouseDoubleClick += delegate { PasteSelected(); };

            var style = new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 7, 10, 7)));
            style.Setters.Add(new Setter(Control.MarginProperty, new Thickness(2)));
            style.Setters.Add(new Setter(Control.BackgroundProperty, System.Windows.Media.Brushes.Transparent));
            style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));
            var tmpl = new ControlTemplate(typeof(ListBoxItem));
            var bf = new FrameworkElementFactory(typeof(Border));
            bf.Name = "B";
            bf.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            bf.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bf.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            bf.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            tmpl.VisualTree = bf;
            var trig = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
            trig.Setters.Add(new Setter(Border.BackgroundProperty, BrushFromHex(sel), "B"));
            tmpl.Triggers.Add(trig);
            style.Setters.Add(new Setter(Control.TemplateProperty, tmpl));
            _clipList.ItemContainerStyle = style;

            var itemTmpl = new DataTemplate(typeof(ClipEntry));
            var grid = new FrameworkElementFactory(typeof(Grid));
            var c1 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c1.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            var c2 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c2.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
            grid.AppendChild(c1);
            grid.AppendChild(c2);

            var tb = new FrameworkElementFactory(typeof(TextBlock));
            tb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Preview"));
            tb.SetValue(TextBlock.ForegroundProperty, BrushFromHex(text));
            tb.SetValue(TextBlock.FontSizeProperty, 12.5);
            tb.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            tb.SetValue(Grid.ColumnProperty, 0);

            var badge = new FrameworkElementFactory(typeof(TextBlock));
            badge.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Badge"));
            badge.SetValue(TextBlock.ForegroundProperty, BrushFromHex(accent));
            badge.SetValue(TextBlock.FontSizeProperty, 10.0);
            badge.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            badge.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 0, 0, 0));
            badge.SetValue(Grid.ColumnProperty, 1);

            grid.AppendChild(tb);
            grid.AppendChild(badge);
            itemTmpl.VisualTree = grid;
            _clipList.ItemTemplate = itemTmpl;

            stack.Children.Add(_clipList);
            card.Child = stack;
            Content = card;
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon();
            _trayIcon.Icon = SystemIcons.Shield;
            _trayIcon.Text = "ZenSnap + ZenClip (Ctrl+Alt+Flechas / Ctrl+Shift+V)";
            _trayIcon.Visible = true;

            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Abrir ZenClip (Ctrl+Shift+V)", null, delegate { Dispatcher.Invoke(ShowClipPopup); });
            menu.Items.Add("Salir", null, delegate
            {
                _isClosingApp = true;
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                Dispatcher.Invoke(delegate { Application.Current.Shutdown(); });
            });
            _trayIcon.ContextMenuStrip = menu;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var helper = new WindowInteropHelper(this);
            IntPtr h = helper.Handle;
            _hwndSource = HwndSource.FromHwnd(h);
            _hwndSource.AddHook(WndProc);

            RegisterHotKey(h, HK_LEFT, MOD_CONTROL | MOD_ALT, 0x25);   // Left
            RegisterHotKey(h, HK_UP, MOD_CONTROL | MOD_ALT, 0x26);     // Up
            RegisterHotKey(h, HK_RIGHT, MOD_CONTROL | MOD_ALT, 0x27);  // Right
            RegisterHotKey(h, HK_DOWN, MOD_CONTROL | MOD_ALT, 0x28);   // Down
            RegisterHotKey(h, HK_THIRD1, MOD_CONTROL | MOD_SHIFT | MOD_ALT, 0x31); // Ctrl+Shift+Alt+1 (no choca con AltGr)
            RegisterHotKey(h, HK_THIRD2, MOD_CONTROL | MOD_SHIFT | MOD_ALT, 0x32); // Ctrl+Shift+Alt+2
            RegisterHotKey(h, HK_THIRD3, MOD_CONTROL | MOD_SHIFT | MOD_ALT, 0x33); // Ctrl+Shift+Alt+3
            RegisterHotKey(h, HK_TOPMOST, MOD_CONTROL | MOD_ALT, 0x54);// T
            RegisterHotKey(h, HK_CLIP, MOD_CONTROL | MOD_SHIFT, 0x56); // V

            AddClipboardFormatListener(h);
            CaptureCurrentClipboard();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_CLIPBOARDUPDATE)
            {
                CaptureCurrentClipboard();
                handled = true;
            }
            else if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                switch (id)
                {
                    case HK_LEFT: SnapActiveWindow(0.0, 0.5, false); break;
                    case HK_RIGHT: SnapActiveWindow(0.5, 0.5, false); break;
                    case HK_UP: MaximizeActiveWindow(); break;
                    case HK_DOWN: CenterActiveWindow(); break;
                    case HK_THIRD1: SnapActiveWindow(0.0, 1.0 / 3.0, false); break;
                    case HK_THIRD2: SnapActiveWindow(1.0 / 3.0, 1.0 / 3.0, false); break;
                    case HK_THIRD3: SnapActiveWindow(2.0 / 3.0, 1.0 / 3.0, false); break;
                    case HK_TOPMOST: ToggleTopmostActiveWindow(); break;
                    case HK_CLIP:
                        if (IsVisible) Hide();
                        else ShowClipPopup();
                        break;
                }
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void SnapActiveWindow(double xFrac, double wFrac, bool centerVert)
        {
            IntPtr hWnd = GetForegroundWindow();
            if (hWnd == IntPtr.Zero) return;
            var screen = Forms.Screen.FromHandle(hWnd);
            var wa = screen.WorkingArea;
            if (IsZoomed(hWnd)) ShowWindow(hWnd, SW_RESTORE);
            int x = wa.Left + (int)(wa.Width * xFrac);
            int w = (int)(wa.Width * wFrac);
            SetWindowPos(hWnd, IntPtr.Zero, x, wa.Top, w, wa.Height, SWP_NOZORDER);
        }

        private void MaximizeActiveWindow()
        {
            IntPtr hWnd = GetForegroundWindow();
            if (hWnd == IntPtr.Zero) return;
            ShowWindow(hWnd, SW_MAXIMIZE);
        }

        private void CenterActiveWindow()
        {
            IntPtr hWnd = GetForegroundWindow();
            if (hWnd == IntPtr.Zero) return;
            var wa = Forms.Screen.FromHandle(hWnd).WorkingArea;
            if (IsZoomed(hWnd)) ShowWindow(hWnd, SW_RESTORE);
            int w = (int)(wa.Width * 0.74);
            int h = (int)(wa.Height * 0.80);
            int x = wa.Left + (wa.Width - w) / 2;
            int y = wa.Top + (wa.Height - h) / 2;
            SetWindowPos(hWnd, IntPtr.Zero, x, y, w, h, SWP_NOZORDER);
        }

        private void ToggleTopmostActiveWindow()
        {
            IntPtr hWnd = GetForegroundWindow();
            if (hWnd == IntPtr.Zero) return;
            int ex = GetWindowLong(hWnd, GWL_EXSTYLE);
            bool isTop = (ex & WS_EX_TOPMOST) != 0;
            SetWindowPos(hWnd, isTop ? HWND_NOTOPMOST : HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            ShowToast(isTop ? "Ventana desfijada" : "Ventana fijada siempre encima");
        }

        private Rect GetActiveScreenWorkArea()
        {
            double sx = 1.0, sy = 1.0;
            try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) { sx = g.DpiX / 96.0; sy = g.DpiY / 96.0; } } catch { }
            var waPx = Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
            return new Rect(waPx.Left / sx, waPx.Top / sy, waPx.Width / sx, waPx.Height / sy);
        }

        private void ShowToast(string message)
        {
            string bg, border, text, muted, accent, sel;
            GetThemeColors(out bg, out border, out text, out muted, out accent, out sel);

            var toast = new Window
            {
                Width = 280, Height = 44,
                WindowStyle = WindowStyle.None, AllowsTransparency = true,
                Background = System.Windows.Media.Brushes.Transparent,
                Topmost = true, ShowInTaskbar = false, ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            var wa = GetActiveScreenWorkArea();
            toast.Left = (wa.Width - toast.Width) / 2 + wa.Left;
            toast.Top = wa.Bottom - 84;

            toast.Content = new Border
            {
                Background = BrushFromHex(bg),
                BorderBrush = BrushFromHex(accent),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Child = new TextBlock
                {
                    Text = message,
                    Foreground = BrushFromHex(text),
                    FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            toast.Show();

            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
            t.Tick += delegate { t.Stop(); toast.Close(); };
            t.Start();
        }

        private void CaptureCurrentClipboard()
        {
            try
            {
                if (!Clipboard.ContainsText()) return;
                string txt = Clipboard.GetText();
                if (string.IsNullOrWhiteSpace(txt)) return;
                _history.RemoveAll(delegate(ClipEntry e) { return e.Text == txt; });
                _history.Insert(0, new ClipEntry
                {
                    Text = txt,
                    Preview = MakePreview(txt),
                    Pinned = _pinnedTexts.Contains(txt)
                });
                if (_history.Count > 25) _history.RemoveAt(_history.Count - 1);
            }
            catch { }
        }

        private string MakePreview(string txt)
        {
            string oneLine = txt.Replace("\r", " ").Replace("\n", " ").Trim();
            while (oneLine.Contains("  ")) oneLine = oneLine.Replace("  ", " ");
            return (oneLine.Length > 72) ? oneLine.Substring(0, 72) + "..." : oneLine;
        }

        private void ShowClipPopup()
        {
            _prevForeground = GetForegroundWindow();
            BuildClipUi();
            RefreshClipList();
            _lastShownUtc = DateTime.UtcNow;

            var wa = GetActiveScreenWorkArea();
            Left = (wa.Width - Width) / 2 + wa.Left;
            Top = wa.Top + wa.Height * 0.22;

            Show();
            Activate();
            SetForegroundWindow(new WindowInteropHelper(this).Handle);
            _clipList.Focus();
        }

        private void RefreshClipList()
        {
            var combined = new List<ClipEntry>();
            foreach (var p in _pinnedTexts)
            {
                combined.Add(new ClipEntry { Text = p, Preview = MakePreview(p), Pinned = true });
            }
            foreach (var h in _history)
            {
                if (!_pinnedTexts.Contains(h.Text))
                {
                    combined.Add(new ClipEntry { Text = h.Text, Preview = h.Preview, Pinned = false });
                }
            }
            if (combined.Count == 0)
            {
                combined.Add(new ClipEntry { Text = "", Preview = "(Portapapeles vacío: copia texto y aparecerá aquí)", Pinned = false });
            }
            _clipList.ItemsSource = combined;
            _clipList.SelectedIndex = 0;
        }

        private void OnClipKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { Hide(); e.Handled = true; }
            else if (e.Key == Key.Enter) { PasteSelected(); e.Handled = true; }
            else if (e.Key == Key.P)
            {
                var item = _clipList.SelectedItem as ClipEntry;
                if (item != null && !string.IsNullOrEmpty(item.Text))
                {
                    if (_pinnedTexts.Contains(item.Text)) _pinnedTexts.Remove(item.Text);
                    else _pinnedTexts.Insert(0, item.Text);
                    SavePins();
                    RefreshClipList();
                }
                e.Handled = true;
            }
        }

        private void PasteSelected()
        {
            var item = _clipList.SelectedItem as ClipEntry;
            Hide();
            if (item != null && !string.IsNullOrEmpty(item.Text))
            {
                try { Clipboard.SetText(item.Text); } catch { }
                if (_prevForeground != IntPtr.Zero)
                {
                    SetForegroundWindow(_prevForeground);
                    Thread.Sleep(60);
                    Forms.SendKeys.SendWait("^v");
                }
            }
        }

        private void LoadPins()
        {
            _pinnedTexts.Clear();
            try
            {
                if (File.Exists(_pinsFile))
                {
                    foreach (var b64 in File.ReadAllLines(_pinsFile))
                    {
                        if (!string.IsNullOrWhiteSpace(b64))
                        {
                            _pinnedTexts.Add(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(b64)));
                        }
                    }
                }
            }
            catch { }
        }

        private void SavePins()
        {
            try
            {
                var lines = _pinnedTexts.Select(delegate(string s) { return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(s)); }).ToArray();
                File.WriteAllLines(_pinsFile, lines);
            }
            catch { }
        }

        private void CheckAutoGaming()
        {
            if (!File.Exists(_autoGameFlag)) return;
            bool gameRunning = false;
            foreach (var g in _gameProcesses)
            {
                if (Process.GetProcessesByName(g).Length > 0)
                {
                    gameRunning = true;
                    break;
                }
            }

            if (gameRunning && !_autoGamingActive)
            {
                _autoGamingActive = true;
                RunHidden("powercfg", "/setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
                StopProcessesQuietly(new string[] { "Docker Desktop", "com.docker.backend", "ollama", "ollama app" });
                ShowToast("Auto-Gaming activado (Alto rendimiento)");
            }
            else if (!gameRunning && _autoGamingActive)
            {
                _autoGamingActive = false;
                RunHidden("powercfg", "/setactive 381b4222-f694-41f0-9685-ff5bb260df5e");
                ShowToast("Auto-Gaming finalizado (Plan equilibrado)");
            }
        }

        private void StopProcessesQuietly(string[] names)
        {
            foreach (var n in names)
            {
                try
                {
                    foreach (var p in Process.GetProcessesByName(n)) p.Kill();
                }
                catch { }
            }
        }

        private void RunHidden(string file, string args)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = file, Arguments = args, UseShellExecute = false, CreateNoWindow = true });
            }
            catch { }
        }

        private void OnDeactivated(object sender, EventArgs e)
        {
            if ((DateTime.UtcNow - _lastShownUtc).TotalMilliseconds < 350) return;
            if (IsVisible) Hide();
        }

        private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_isClosingApp) { e.Cancel = true; Hide(); return; }
            if (_hwndSource != null)
            {
                IntPtr h = _hwndSource.Handle;
                for (int id = HK_LEFT; id <= HK_CLIP; id++) UnregisterHotKey(h, id);
                RemoveClipboardFormatListener(h);
                _hwndSource.RemoveHook(WndProc);
            }
        }
    }

    public static class Program
    {
        private static Mutex _mutex;

        [STAThread]
        public static void Main()
        {
            bool createdNew;
            _mutex = new Mutex(true, "ZenSnap_SingleInstance_Mutex", out createdNew);
            if (!createdNew) return;

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Startup += delegate
            {
                var win = new SnapHostWindow();
                new WindowInteropHelper(win).EnsureHandle();
            };
            app.Run();
        }
    }
}
