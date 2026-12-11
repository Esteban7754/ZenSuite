using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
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
using IOPath = System.IO.Path;

namespace ZenGlass
{
    public class CalEvent
    {
        public string DateKey; // yyyy-MM-dd
        public string Time;    // HH:mm
        public string Title;
    }

    public class StudySession
    {
        public string DateKey;
        public string StartTime;
        public string EndTime;
        public int Seconds;
    }

    public class StudyTracker
    {
        private readonly string _logFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\glass\study_log.txt";
        private readonly string _sessionsFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\glass\study_sessions.txt";
        private Dictionary<string, int> _dailySeconds = new Dictionary<string, int>();
        private List<StudySession> _sessions = new List<StudySession>();
        private DateTime _sessionStartUtc = DateTime.MinValue;
        private DateTime _sessionStartLocal = DateTime.MinValue;
        private DateTime _blockStartLocal = DateTime.MinValue;
        private int _blockAccumSeconds = 0;
        public bool IsRunning { get; private set; }

        public StudyTracker()
        {
            Load();
        }

        private string TodayKey() { return DateTime.Today.ToString("yyyy-MM-dd"); }

        public void Toggle()
        {
            if (IsRunning)
            {
                int added = CommitRunningSession();
                int totalBlock = _blockAccumSeconds + added;
                if (totalBlock >= 30)
                {
                    _sessions.Insert(0, new StudySession
                    {
                        DateKey = TodayKey(),
                        StartTime = _blockStartLocal.ToString("HH:mm"),
                        EndTime = DateTime.Now.ToString("HH:mm"),
                        Seconds = totalBlock
                    });
                    SaveSessions();
                }
                _blockAccumSeconds = 0;
                IsRunning = false;
                Save();
            }
            else
            {
                _sessionStartUtc = DateTime.UtcNow;
                _sessionStartLocal = DateTime.Now;
                _blockStartLocal = _sessionStartLocal;
                _blockAccumSeconds = 0;
                IsRunning = true;
            }
        }

        public void FlushIfRunning()
        {
            if (!IsRunning) return;
            int added = CommitRunningSession();
            _blockAccumSeconds += added;
            _sessionStartUtc = DateTime.UtcNow;
            Save();
        }

        public void ResetToday()
        {
            IsRunning = false;
            _blockAccumSeconds = 0;
            _dailySeconds[TodayKey()] = 0;
            Save();
        }

        private int CommitRunningSession()
        {
            if (!IsRunning) return 0;
            int elapsed = (int)Math.Max(0, (DateTime.UtcNow - _sessionStartUtc).TotalSeconds);
            string k = TodayKey();
            int prev;
            _dailySeconds.TryGetValue(k, out prev);
            _dailySeconds[k] = prev + elapsed;
            return elapsed;
        }

        public int GetSecondsForDate(DateTime date)
        {
            string k = date.ToString("yyyy-MM-dd");
            if (date.Date == DateTime.Today) return GetTodaySeconds();
            int s;
            return _dailySeconds.TryGetValue(k, out s) ? s : 0;
        }

        public int GetTodaySeconds()
        {
            string k = TodayKey();
            int saved;
            _dailySeconds.TryGetValue(k, out saved);
            if (IsRunning)
            {
                saved += (int)Math.Max(0, (DateTime.UtcNow - _sessionStartUtc).TotalSeconds);
            }
            return saved;
        }

        public int GetRangeSeconds(int days)
        {
            int total = 0;
            DateTime today = DateTime.Today;
            for (int i = 0; i < days; i++) total += GetSecondsForDate(today.AddDays(-i));
            return total;
        }

        public int GetWeekSeconds() { return GetRangeSeconds(7); }
        public int GetMonthSeconds() { return GetRangeSeconds(30); }

        public int GetStreakDays()
        {
            int streak = 0;
            DateTime d = DateTime.Today;
            if (GetSecondsForDate(d) < 60) d = d.AddDays(-1);
            while (GetSecondsForDate(d) >= 60 && streak < 365)
            {
                streak++;
                d = d.AddDays(-1);
            }
            return streak;
        }

        public List<StudySession> GetRecentSessions(int max)
        {
            return _sessions.Take(max).ToList();
        }

        public static string FormatShort(int totalSec)
        {
            int h = totalSec / 3600;
            int m = (totalSec % 3600) / 60;
            return string.Format("{0}h {1:00}m", h, m);
        }

        public static string FormatLive(int totalSec)
        {
            int h = totalSec / 3600;
            int m = (totalSec % 3600) / 60;
            int s = totalSec % 60;
            return string.Format("{0:00}:{1:00}:{2:00}", h, m, s);
        }

        private void Load()
        {
            _dailySeconds.Clear();
            _sessions.Clear();
            try
            {
                if (File.Exists(_logFile))
                {
                    foreach (var line in File.ReadAllLines(_logFile))
                    {
                        var p = line.Split('|');
                        int sec;
                        if (p.Length >= 2 && int.TryParse(p[1], out sec)) _dailySeconds[p[0]] = sec;
                    }
                }
                if (File.Exists(_sessionsFile))
                {
                    foreach (var line in File.ReadAllLines(_sessionsFile))
                    {
                        var p = line.Split('|');
                        int sec;
                        if (p.Length >= 4 && int.TryParse(p[3], out sec))
                        {
                            _sessions.Add(new StudySession { DateKey = p[0], StartTime = p[1], EndTime = p[2], Seconds = sec });
                        }
                    }
                }
            }
            catch { }
        }

        private void Save()
        {
            try
            {
                var lines = _dailySeconds.OrderByDescending(delegate(KeyValuePair<string, int> kv) { return kv.Key; })
                    .Take(120)
                    .Select(delegate(KeyValuePair<string, int> kv) { return kv.Key + "|" + kv.Value; })
                    .ToArray();
                File.WriteAllLines(_logFile, lines);
            }
            catch { }
        }

        private void SaveSessions()
        {
            try
            {
                var lines = _sessions.Take(200)
                    .Select(delegate(StudySession s) { return s.DateKey + "|" + s.StartTime + "|" + s.EndTime + "|" + s.Seconds; })
                    .ToArray();
                File.WriteAllLines(_sessionsFile, lines);
            }
            catch { }
        }
    }

    public static class FocusGuard
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int count);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        private static DateTime _lastTabCloseUtc = DateTime.MinValue;

        private static readonly string[] _blockedGames = new string[]
        {
            "League of Legends", "LeagueClient", "LeagueClientUx",
            "RiotClientServices", "RiotClientUx", "VALORANT-Win64-Shipping",
            "Blitz", "steam", "steamwebhelper", "EpicGamesLauncher",
            "cs2", "GTA5", "eldenring", "Cyberpunk2077",
            "FortniteClient-Win64-Shipping", "RocketLeague", "r5apex",
            "Overwatch", "Minecraft.Windows", "baldursgate3", "helldivers2"
        };

        private static readonly string[] _browsers = new string[]
        {
            "brave", "chrome", "msedge", "firefox", "opera"
        };

        // Blocked entertainment/social site title markers (YouTube is explicitly ALLOWED!)
        private static readonly string[] _blockedSitePatterns = new string[]
        {
            " / x", "on x:", "twitter", "instagram", "tiktok", "twitch",
            "reddit", "netflix", "disney+", "prime video", "kick.com",
            "9gag", "facebook", "threads", "marca.com", "as.com"
        };

        public static string Enforce()
        {
            // 1. Block games & game launchers
            foreach (var g in _blockedGames)
            {
                try
                {
                    var procs = Process.GetProcessesByName(g);
                    if (procs.Length > 0)
                    {
                        foreach (var p in procs) { try { p.Kill(); } catch { } }
                        return "🛡 Juego bloqueado en Estudio: " + g;
                    }
                }
                catch { }
            }

            // 2. Block entertainment tabs in browsers (allowing YouTube / YouTube Music)
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg != IntPtr.Zero && (DateTime.UtcNow - _lastTabCloseUtc).TotalMilliseconds > 1200)
                {
                    uint pid;
                    GetWindowThreadProcessId(fg, out pid);
                    string pName = "";
                    try { pName = Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant(); } catch { }

                    if (_browsers.Contains(pName))
                    {
                        var sb = new System.Text.StringBuilder(512);
                        GetWindowText(fg, sb, sb.Capacity);
                        string title = sb.ToString();
                        string lower = title.ToLowerInvariant();

                        // Always allow YouTube / YouTube Music
                        if (lower.Contains("youtube")) return null;

                        foreach (var pat in _blockedSitePatterns)
                        {
                            if (lower.Contains(pat))
                            {
                                _lastTabCloseUtc = DateTime.UtcNow;
                                Forms.SendKeys.SendWait("^w");
                                return "🛡 Pestaña bloqueada en Estudio: " + pat.Trim();
                            }
                        }
                    }
                }
            }
            catch { }

            return null;
        }
    }

    public static class NativeUtil
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const byte VK_LWIN = 0x5B;
        public const byte VK_N = 0x4E;
        public const byte VK_VOLUME_MUTE = 0xAD;
        public const byte VK_VOLUME_DOWN = 0xAE;
        public const byte VK_VOLUME_UP = 0xAF;
        public const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        public const byte VK_MEDIA_PREV_TRACK = 0xB1;
        public const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        public const uint KEYEVENTF_KEYUP = 0x0002;

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        public static void OpenWindowsNotifications()
        {
            keybd_event(VK_LWIN, 0, 0, UIntPtr.Zero);
            keybd_event(VK_N, 0, 0, UIntPtr.Zero);
            keybd_event(VK_N, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        public static void HideFromAltTab(Window win)
        {
            var h = new WindowInteropHelper(win).Handle;
            int ex = GetWindowLong(h, GWL_EXSTYLE);
            SetWindowLong(h, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW);
        }

        public static void SendKey(byte vk)
        {
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        public static MediaColor C(string hex)
        {
            return (MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        }

        public static MediaBrush B(string hex)
        {
            return new MediaBrush(C(hex));
        }

        public static Border MakeLiquidGlassCard(double cornerRadius, Thickness padding)
        {
            var borderBrush = new LinearGradientBrush(C("#58FFFFFF"), C("#1EFFFFFF"), 135);
            var bgBrush = new LinearGradientBrush(C("#C8111520"), C("#B8090C14"), 135);
            return new Border
            {
                Margin = new Thickness(12),
                Padding = padding,
                CornerRadius = new CornerRadius(cornerRadius),
                Background = bgBrush,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect
                {
                    Color = MediaColor.FromRgb(0, 0, 0),
                    BlurRadius = 24,
                    ShadowDepth = 6,
                    Opacity = 0.55
                }
            };
        }

        public static Rect GetWorkAreaDip(Forms.Screen scr)
        {
            double scaleX = 1.0, scaleY = 1.0;
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    scaleX = g.DpiX / 96.0;
                    scaleY = g.DpiY / 96.0;
                }
            }
            catch { }
            var wa = scr.WorkingArea;
            return new Rect(wa.Left / scaleX, wa.Top / scaleY, wa.Width / scaleX, wa.Height / scaleY);
        }

        public static string DetectNowPlaying(out string artist)
        {
            artist = "Windows Media";
            try
            {
                // Check Spotify
                foreach (var p in Process.GetProcessesByName("Spotify"))
                {
                    string t = p.MainWindowTitle;
                    if (!string.IsNullOrWhiteSpace(t) && !t.Equals("Spotify", StringComparison.OrdinalIgnoreCase) && !t.Equals("Spotify Free", StringComparison.OrdinalIgnoreCase) && !t.Equals("Spotify Premium", StringComparison.OrdinalIgnoreCase))
                    {
                        int dash = t.IndexOf(" - ");
                        if (dash > 0)
                        {
                            artist = t.Substring(0, dash).Trim();
                            return t.Substring(dash + 3).Trim();
                        }
                        artist = "Spotify";
                        return t;
                    }
                }
                // Check browsers playing YouTube / YouTube Music
                string[] browsers = new string[] { "chrome", "msedge", "brave", "firefox", "opera" };
                foreach (var b in browsers)
                {
                    foreach (var p in Process.GetProcessesByName(b))
                    {
                        string t = p.MainWindowTitle;
                        if (string.IsNullOrWhiteSpace(t)) continue;
                        if (t.IndexOf("YouTube", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            string clean = t.Replace(" - YouTube Music", "").Replace(" - YouTube", "").Replace(" - Google Chrome", "").Replace(" - Microsoft​ Edge", "").Replace(" - Brave", "").Trim();
                            artist = t.IndexOf("YouTube Music", StringComparison.OrdinalIgnoreCase) >= 0 ? "YouTube Music" : "YouTube";
                            if (!string.IsNullOrEmpty(clean) && clean != "YouTube") return clean;
                        }
                    }
                }
            }
            catch { }
            artist = "Listo para reproducir";
            return "Sin reproducción";
        }
    }

    // 1. TOP-CENTER DYNAMIC ISLAND PILL (ALWAYS ON TOP + HOVER NOTIFICATIONS)
    public class TopPillWindow : Window
    {
        private TextBlock _musicText;
        private TextBlock _eventText;
        private TextBlock _clockText;
        private Border _studyBtnBorder;
        private Border _studyDot;
        private TextBlock _studyText;
        private StackPanel _compactStudyRow;
        private TextBlock _compactStudyText;
        private TextBlock _studySummaryText;
        private Border[] _eqBars = new Border[4];
        private StackPanel _contentRow;
        private Border _notifDrawer;
        private StackPanel _notifListPanel;
        private Button _foldBtn;
        private bool _folded = false;
        private DispatcherTimer _leaveTimer;
        private readonly Random _rng = new Random();

        private Rect _workArea;
        public Action OnCycleWall;
        public Action OnToggleStudy;
        public Action OnResetStudy;
        public Action OnOpenStats;

        public TopPillWindow(Rect workArea)
        {
            _workArea = workArea;
            Title = "ZenGlass Pill";
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;

            BuildUi();

            _leaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
            _leaveTimer.Tick += delegate
            {
                _leaveTimer.Stop();
                if (!IsMouseOver && _notifDrawer != null)
                {
                    _notifDrawer.Visibility = Visibility.Collapsed;
                }
            };

            MouseEnter += delegate
            {
                _leaveTimer.Stop();
                if (!_folded && _notifDrawer != null)
                {
                    _notifDrawer.Visibility = Visibility.Visible;
                }
            };
            MouseLeave += delegate
            {
                _leaveTimer.Stop();
                _leaveTimer.Start();
            };

            SourceInitialized += delegate { NativeUtil.HideFromAltTab(this); CenterTop(); };
            SizeChanged += delegate { CenterTop(); };
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2 && OnCycleWall != null) OnCycleWall();
            };
        }

        private void CenterTop()
        {
            Left = (_workArea.Width - ActualWidth) / 2.0 + _workArea.Left;
            Top = _workArea.Top + 6;
        }

        private void BuildUi()
        {
            var pill = NativeUtil.MakeLiquidGlassCard(18, new Thickness(14, 7, 12, 7));
            pill.Margin = new Thickness(8);

            var outerStack = new StackPanel();
            var mainRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _contentRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            // Music segment
            _contentRow.Children.Add(new TextBlock
            {
                Text = "♪",
                Foreground = NativeUtil.B("#93C5FD"),
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0)
            });

            _musicText = new TextBlock
            {
                Text = "Sin reproducción",
                Foreground = NativeUtil.B("#F1F5F9"),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                MaxWidth = 190,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            _contentRow.Children.Add(_musicText);

            // Equalizer bars
            var eqPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Bottom,
                Height = 12,
                Margin = new Thickness(8, 0, 12, 1)
            };
            for (int i = 0; i < 4; i++)
            {
                _eqBars[i] = new Border
                {
                    Width = 2.4,
                    Height = 4,
                    CornerRadius = new CornerRadius(1.2),
                    Background = NativeUtil.B("#60A5FA"),
                    Margin = new Thickness(1.2, 0, 1.2, 0),
                    VerticalAlignment = VerticalAlignment.Bottom
                };
                eqPanel.Children.Add(_eqBars[i]);
            }
            _contentRow.Children.Add(eqPanel);

            // Divider 1
            _contentRow.Children.Add(MakeSep());

            // Event segment
            _contentRow.Children.Add(new Border
            {
                Width = 7, Height = 7, CornerRadius = new CornerRadius(4),
                Background = NativeUtil.B("#FB923C"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0)
            });

            _eventText = new TextBlock
            {
                Text = "Sin eventos hoy",
                Foreground = NativeUtil.B("#CBD5E1"),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 12,
                MaxWidth = 175,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            _contentRow.Children.Add(_eventText);

            // Divider 2
            _contentRow.Children.Add(MakeSep());

            // Study Clock-In Pill (1-click toggle)
            _studyBtnBorder = new Border
            {
                Background = NativeUtil.B("#1EFFFFFF"),
                BorderBrush = NativeUtil.B("#33FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 2, 8, 2),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Clic para fichar entrada / pausar estudio"
            };
            var studyRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _studyDot = new Border
            {
                Width = 6.5, Height = 6.5, CornerRadius = new CornerRadius(3.5),
                Background = NativeUtil.B("#64748B"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            };
            _studyText = new TextBlock
            {
                Text = "0h 00m",
                Foreground = NativeUtil.B("#E2E8F0"),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Code"),
                FontSize = 11.2,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            studyRow.Children.Add(_studyDot);
            studyRow.Children.Add(_studyText);
            _studyBtnBorder.Child = studyRow;
            _studyBtnBorder.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (OnToggleStudy != null) OnToggleStudy();
            };
            _contentRow.Children.Add(_studyBtnBorder);

            // Divider 3
            _contentRow.Children.Add(MakeSep());

            mainRow.Children.Add(_contentRow);

            // Clock segment (always visible even when folded)
            _clockText = new TextBlock
            {
                Text = "00:00",
                Foreground = NativeUtil.B("#FFFFFF"),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            mainRow.Children.Add(_clockText);

            // Compact green study indicator shown ONLY when folded + clocked in
            _compactStudyRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
                Visibility = Visibility.Collapsed,
                Cursor = Cursors.Hand,
                ToolTip = "Estudiando (clic para pausar)"
            };
            _compactStudyRow.Children.Add(new Border
            {
                Width = 6, Height = 6, CornerRadius = new CornerRadius(3),
                Background = NativeUtil.B("#34D399"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            });
            _compactStudyText = new TextBlock
            {
                Text = "00:00:00",
                Foreground = NativeUtil.B("#34D399"),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Code"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _compactStudyRow.Children.Add(_compactStudyText);
            _compactStudyRow.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (OnToggleStudy != null) OnToggleStudy();
            };
            mainRow.Children.Add(_compactStudyRow);

            _foldBtn = new Button
            {
                Content = "▴",
                Foreground = NativeUtil.B("#94A3B8"),
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = 11,
                Cursor = Cursors.Hand,
                Padding = new Thickness(2, 0, 2, 0)
            };
            _foldBtn.Click += delegate
            {
                _folded = !_folded;
                _contentRow.Visibility = _folded ? Visibility.Collapsed : Visibility.Visible;
                if (_folded && _notifDrawer != null) _notifDrawer.Visibility = Visibility.Collapsed;
                _clockText.FontSize = _folded ? 18.0 : 12.5;
                _clockText.Margin = _folded ? new Thickness(4, 0, 8, 0) : new Thickness(0, 0, 8, 0);
                if (!_folded && _compactStudyRow != null) _compactStudyRow.Visibility = Visibility.Collapsed;
                _foldBtn.Content = _folded ? "▾" : "▴";
            };
            mainRow.Children.Add(_foldBtn);

            outerStack.Children.Add(mainRow);

            // Hover Notification Drawer (Dynamic Island expansion)
            _notifDrawer = new Border
            {
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 8, 0, 2),
                Padding = new Thickness(4, 8, 4, 2),
                BorderBrush = NativeUtil.B("#26FFFFFF"),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            var drawerStack = new StackPanel();

            var drawerHead = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            drawerHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            drawerHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            drawerHead.Children.Add(new TextBlock
            {
                Text = "🔔 NOTIFICACIONES Y AVISOS",
                Foreground = NativeUtil.B("#94A3B8"),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });

            var openWinNotif = new Button
            {
                Content = "Centro de Windows (Win+N)",
                Foreground = NativeUtil.B("#93C5FD"),
                Background = NativeUtil.B("#1EFFFFFF"),
                BorderThickness = new Thickness(0),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(8, 2, 8, 2),
                Cursor = Cursors.Hand
            };
            openWinNotif.Click += delegate
            {
                _notifDrawer.Visibility = Visibility.Collapsed;
                NativeUtil.OpenWindowsNotifications();
            };
            Grid.SetColumn(openWinNotif, 1);
            drawerHead.Children.Add(openWinNotif);
            drawerStack.Children.Add(drawerHead);

            _notifListPanel = new StackPanel();
            drawerStack.Children.Add(_notifListPanel);

            // Study tracker summary bar inside hover drawer
            var studyFoot = new Grid { Margin = new Thickness(0, 7, 0, 2) };
            studyFoot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            studyFoot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _studySummaryText = new TextBlock
            {
                Text = "📚 Hoy: 0h 00m · Semana: 0h 00m",
                Foreground = NativeUtil.B("#A7F3D0"),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_studySummaryText, 0);
            studyFoot.Children.Add(_studySummaryText);

            var studyBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var toggleStudyBtn = new Button
            {
                Content = "Fichar / Pausar",
                Foreground = NativeUtil.B("#34D399"),
                Background = NativeUtil.B("#1EFFFFFF"),
                BorderThickness = new Thickness(0),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(7, 2, 7, 2),
                Cursor = Cursors.Hand
            };
            toggleStudyBtn.Click += delegate { if (OnToggleStudy != null) OnToggleStudy(); };

            var statsStudyBtn = new Button
            {
                Content = "📊",
                ToolTip = "Ver estadísticas, gráfico mensual e historial",
                Foreground = NativeUtil.B("#93C5FD"),
                Background = NativeUtil.B("#1EFFFFFF"),
                BorderThickness = new Thickness(0),
                FontSize = 11,
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = Cursors.Hand
            };
            statsStudyBtn.Click += delegate { if (OnOpenStats != null) OnOpenStats(); };

            var resetStudyBtn = new Button
            {
                Content = "↺",
                ToolTip = "Reiniciar contador de hoy",
                Foreground = NativeUtil.B("#94A3B8"),
                Background = NativeUtil.B("#1EFFFFFF"),
                BorderThickness = new Thickness(0),
                FontSize = 11,
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = Cursors.Hand
            };
            resetStudyBtn.Click += delegate { if (OnResetStudy != null) OnResetStudy(); };

            studyBtns.Children.Add(toggleStudyBtn);
            studyBtns.Children.Add(statsStudyBtn);
            studyBtns.Children.Add(resetStudyBtn);
            Grid.SetColumn(studyBtns, 1);
            studyFoot.Children.Add(studyBtns);
            drawerStack.Children.Add(studyFoot);

            _notifDrawer.Child = drawerStack;
            outerStack.Children.Add(_notifDrawer);

            pill.Child = outerStack;
            Content = pill;
        }

        private Border MakeSep()
        {
            return new Border
            {
                Width = 1, Height = 13,
                Background = NativeUtil.B("#33FFFFFF"),
                Margin = new Thickness(10, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        public void UpdateDisplay(string track, string artist, string nextEvent, bool isPlaying, List<string> notifications, StudyTracker study)
        {
            _clockText.Text = DateTime.Now.ToString("HH:mm");
            _musicText.Text = isPlaying ? (track + " · " + artist) : "Sin reproducción";
            _eventText.Text = string.IsNullOrEmpty(nextEvent) ? "Sin eventos hoy" : nextEvent;

            if (study != null && _studyText != null)
            {
                int todaySec = study.GetTodaySeconds();
                int weekSec = study.GetWeekSeconds();
                if (study.IsRunning)
                {
                    _studyDot.Background = NativeUtil.B("#34D399");
                    _studyBtnBorder.BorderBrush = NativeUtil.B("#8834D399");
                    _studyBtnBorder.Background = NativeUtil.B("#2834D399");
                    _studyText.Text = StudyTracker.FormatLive(todaySec);
                    _studyText.Foreground = NativeUtil.B("#A7F3D0");
                }
                else
                {
                    _studyDot.Background = NativeUtil.B("#64748B");
                    _studyBtnBorder.BorderBrush = NativeUtil.B("#33FFFFFF");
                    _studyBtnBorder.Background = NativeUtil.B("#1EFFFFFF");
                    _studyText.Text = (todaySec > 0) ? StudyTracker.FormatShort(todaySec) : "Fichar";
                    _studyText.Foreground = NativeUtil.B("#CBD5E1");
                }
                if (_compactStudyRow != null && _compactStudyText != null)
                {
                    if (_folded && study.IsRunning)
                    {
                        _compactStudyText.Text = StudyTracker.FormatLive(todaySec);
                        _compactStudyRow.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        _compactStudyRow.Visibility = Visibility.Collapsed;
                    }
                }
                if (_studySummaryText != null)
                {
                    int monthSec = study.GetMonthSeconds();
                    string shield = study.IsRunning ? " · 🛡 Bloqueo ON" : "";
                    _studySummaryText.Text = "📚 Hoy: " + StudyTracker.FormatShort(todaySec) + " · Sem: " + StudyTracker.FormatShort(weekSec) + " · Mes: " + StudyTracker.FormatShort(monthSec) + shield;
                }
            }

            for (int i = 0; i < 4; i++)
            {
                _eqBars[i].Height = isPlaying ? _rng.Next(3, 12) : 3;
            }

            if (_notifListPanel != null && notifications != null)
            {
                _notifListPanel.Children.Clear();
                if (notifications.Count == 0)
                {
                    _notifListPanel.Children.Add(new TextBlock
                    {
                        Text = "Todo despejado · Sin avisos pendientes",
                        Foreground = NativeUtil.B("#64748B"),
                        FontSize = 11.5,
                        Margin = new Thickness(2, 2, 2, 4)
                    });
                }
                else
                {
                    foreach (var n in notifications)
                    {
                        var row = new Border
                        {
                            Background = NativeUtil.B("#18FFFFFF"),
                            CornerRadius = new CornerRadius(8),
                            Padding = new Thickness(9, 5, 9, 5),
                            Margin = new Thickness(0, 2, 0, 2),
                            Child = new TextBlock
                            {
                                Text = n,
                                Foreground = NativeUtil.B("#E2E8F0"),
                                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                                FontSize = 11.5,
                                TextTrimming = TextTrimming.CharacterEllipsis
                            }
                        };
                        _notifListPanel.Children.Add(row);
                    }
                }
            }
        }
    }

    // 2. CALENDAR WIDGET (TOP-RIGHT)
    public class CalendarWidgetWindow : Window
    {
        private readonly string _eventsFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\glass\calendar_events.txt";
        private readonly CultureInfo _es = new CultureInfo("es-ES");
        private List<CalEvent> _events = new List<CalEvent>();
        private DateTime _selectedDate = DateTime.Today;
        private DateTime _weekAnchor = DateTime.Today;

        private TextBlock _monthTitle;
        private Grid _weekGrid;
        private StackPanel _eventsPanel;
        private Border _addPanel;
        private TextBox _timeInput;
        private TextBox _titleInput;

        public Action OnEventsChanged;

        public CalendarWidgetWindow(Rect workArea)
        {
            Title = "ZenGlass Calendar";
            Width = 310;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            Topmost = false;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;

            LoadEvents();
            BuildUi();
            RenderWeek();
            RenderEvents();

            Left = workArea.Right - Width - 18;
            Top = workArea.Top + 56;

            SourceInitialized += delegate { NativeUtil.HideFromAltTab(this); };
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.OriginalSource is TextBox) return;
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };
        }

        public void ReloadFromDisk()
        {
            LoadEvents();
            RenderWeek();
            RenderEvents();
        }

        public string GetNextTodayEventSummary()
        {
            string todayKey = DateTime.Today.ToString("yyyy-MM-dd");
            var ev = _events.FirstOrDefault(delegate(CalEvent x) { return x.DateKey == todayKey; });
            if (ev == null) return "Sin eventos hoy";
            return (string.IsNullOrEmpty(ev.Time) ? "" : ev.Time + " ") + ev.Title;
        }

        public List<string> GetTodayNotifications()
        {
            var list = new List<string>();
            string todayKey = DateTime.Today.ToString("yyyy-MM-dd");
            foreach (var ev in _events.Where(delegate(CalEvent x) { return x.DateKey == todayKey; }).Take(4))
            {
                list.Add("📅 " + (string.IsNullOrEmpty(ev.Time) ? "" : ev.Time + " · ") + ev.Title);
            }
            return list;
        }

        private void BuildUi()
        {
            var card = NativeUtil.MakeLiquidGlassCard(18, new Thickness(16, 13, 16, 14));
            var stack = new StackPanel();

            // Header
            var topRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleP = new StackPanel { Orientation = Orientation.Horizontal };
            titleP.Children.Add(new TextBlock { Text = "📅", FontSize = 12, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            titleP.Children.Add(new TextBlock { Text = "Calendario", Foreground = NativeUtil.B("#CBD5E1"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(titleP, 0);
            topRow.Children.Add(titleP);

            var hideBtn = MakeIconBtn("×");
            hideBtn.Click += delegate { Hide(); };
            Grid.SetColumn(hideBtn, 1);
            topRow.Children.Add(hideBtn);
            stack.Children.Add(topRow);

            // Month & nav row
            var monthRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            monthRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            monthRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _monthTitle = new TextBlock
            {
                Text = "",
                Foreground = NativeUtil.B("#FFFFFF"),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_monthTitle, 0);
            monthRow.Children.Add(_monthTitle);

            var nav = new StackPanel { Orientation = Orientation.Horizontal };
            var prevW = MakeIconBtn("‹");
            prevW.Click += delegate { _weekAnchor = _weekAnchor.AddDays(-7); RenderWeek(); };
            var nextW = MakeIconBtn("›");
            nextW.Margin = new Thickness(4, 0, 4, 0);
            nextW.Click += delegate { _weekAnchor = _weekAnchor.AddDays(7); RenderWeek(); };
            var addB = MakeIconBtn("+");
            addB.Click += delegate { _addPanel.Visibility = (_addPanel.Visibility == Visibility.Visible) ? Visibility.Collapsed : Visibility.Visible; if (_addPanel.Visibility == Visibility.Visible) _titleInput.Focus(); };
            nav.Children.Add(prevW);
            nav.Children.Add(nextW);
            nav.Children.Add(addB);
            Grid.SetColumn(nav, 1);
            monthRow.Children.Add(nav);
            stack.Children.Add(monthRow);

            // 7-day strip
            _weekGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            for (int i = 0; i < 7; i++) _weekGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stack.Children.Add(_weekGrid);

            // Add event mini form (collapsed by default)
            _addPanel = new Border
            {
                Background = NativeUtil.B("#26FFFFFF"),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 8),
                Visibility = Visibility.Collapsed
            };
            var addGrid = new Grid();
            addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _timeInput = new TextBox { Text = "18:00", Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = NativeUtil.B("#FB923C"), FontSize = 11.5, FontWeight = FontWeights.SemiBold };
            _titleInput = new TextBox { Text = "", Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = NativeUtil.B("#FFFFFF"), CaretBrush = NativeUtil.B("#FFFFFF"), FontSize = 11.5, Margin = new Thickness(6, 0, 0, 0) };
            _titleInput.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    string ttl = (_titleInput.Text ?? "").Trim();
                    if (!string.IsNullOrEmpty(ttl))
                    {
                        _events.Add(new CalEvent { DateKey = _selectedDate.ToString("yyyy-MM-dd"), Time = (_timeInput.Text ?? "").Trim(), Title = ttl });
                        _titleInput.Text = "";
                        _addPanel.Visibility = Visibility.Collapsed;
                        SaveEvents();
                        RenderWeek();
                        RenderEvents();
                        if (OnEventsChanged != null) OnEventsChanged();
                    }
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape)
                {
                    _addPanel.Visibility = Visibility.Collapsed;
                    e.Handled = true;
                }
            };
            Grid.SetColumn(_timeInput, 0);
            Grid.SetColumn(_titleInput, 1);
            addGrid.Children.Add(_timeInput);
            addGrid.Children.Add(_titleInput);
            _addPanel.Child = addGrid;
            stack.Children.Add(_addPanel);

            // Divider
            stack.Children.Add(new Border { Height = 1, Background = NativeUtil.B("#24FFFFFF"), Margin = new Thickness(0, 0, 0, 8) });

            // Events list
            _eventsPanel = new StackPanel();
            stack.Children.Add(_eventsPanel);

            card.Child = stack;
            Content = card;
        }

        private Button MakeIconBtn(string txt)
        {
            return new Button
            {
                Content = txt,
                Foreground = NativeUtil.B("#CBD5E1"),
                Background = NativeUtil.B("#1EFFFFFF"),
                BorderThickness = new Thickness(0),
                Width = 22, Height = 22,
                FontSize = 13,
                Cursor = Cursors.Hand
            };
        }

        private void RenderWeek()
        {
            string m = _weekAnchor.ToString("MMMM yyyy", _es);
            _monthTitle.Text = char.ToUpper(m[0]) + m.Substring(1);

            _weekGrid.Children.Clear();
            int diffToMon = ((int)_weekAnchor.DayOfWeek + 6) % 7;
            DateTime monday = _weekAnchor.AddDays(-diffToMon);
            string[] dayNames = new string[] { "LU", "MA", "MI", "JU", "VI", "SA", "DO" };

            for (int i = 0; i < 7; i++)
            {
                DateTime day = monday.AddDays(i);
                string key = day.ToString("yyyy-MM-dd");
                bool isSel = (day.Date == _selectedDate.Date);
                bool isToday = (day.Date == DateTime.Today);
                bool hasEv = _events.Any(delegate(CalEvent x) { return x.DateKey == key; });

                var col = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Cursor = Cursors.Hand };
                col.Children.Add(new TextBlock
                {
                    Text = dayNames[i],
                    Foreground = NativeUtil.B("#94A3B8"),
                    FontSize = 9.5,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 4)
                });

                var circle = new Border
                {
                    Width = 28, Height = 28,
                    CornerRadius = new CornerRadius(14),
                    Background = isSel ? NativeUtil.B("#FFFFFF") : (isToday ? NativeUtil.B("#33FFFFFF") : System.Windows.Media.Brushes.Transparent),
                    Child = new TextBlock
                    {
                        Text = day.Day.ToString(),
                        Foreground = isSel ? NativeUtil.B("#0F172A") : NativeUtil.B("#F1F5F9"),
                        FontSize = 12,
                        FontWeight = (isSel || isToday) ? FontWeights.Bold : FontWeights.Normal,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                col.Children.Add(circle);

                col.Children.Add(new Border
                {
                    Width = 4, Height = 4, CornerRadius = new CornerRadius(2),
                    Background = hasEv ? NativeUtil.B("#FB923C") : System.Windows.Media.Brushes.Transparent,
                    Margin = new Thickness(0, 3, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Center
                });

                DateTime captured = day;
                col.MouseLeftButtonUp += delegate
                {
                    _selectedDate = captured;
                    RenderWeek();
                    RenderEvents();
                };

                Grid.SetColumn(col, i);
                _weekGrid.Children.Add(col);
            }
        }

        private void RenderEvents()
        {
            _eventsPanel.Children.Clear();
            string key = _selectedDate.ToString("yyyy-MM-dd");
            var dayEvents = _events.Where(delegate(CalEvent x) { return x.DateKey == key; }).ToList();

            if (dayEvents.Count == 0)
            {
                _eventsPanel.Children.Add(new TextBlock
                {
                    Text = "Sin eventos · Pulsa + para añadir",
                    Foreground = NativeUtil.B("#64748B"),
                    FontSize = 11.5,
                    Margin = new Thickness(2, 2, 0, 0)
                });
                return;
            }

            foreach (var ev in dayEvents.Take(4))
            {
                var captured = ev;
                var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var bar = new Border { Width = 3, Height = 16, CornerRadius = new CornerRadius(1.5), Background = NativeUtil.B("#FB923C"), HorizontalAlignment = HorizontalAlignment.Left };
                Grid.SetColumn(bar, 0);

                var tm = new TextBlock { Text = captured.Time, Foreground = NativeUtil.B("#94A3B8"), FontSize = 11.5, Margin = new Thickness(2, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(tm, 1);

                var tl = new TextBlock { Text = captured.Title, Foreground = NativeUtil.B("#F1F5F9"), FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(tl, 2);

                var del = new TextBlock { Text = "✕", Foreground = NativeUtil.B("#64748B"), FontSize = 10, Cursor = Cursors.Hand, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                del.MouseLeftButtonUp += delegate
                {
                    _events.Remove(captured);
                    SaveEvents();
                    RenderWeek();
                    RenderEvents();
                    if (OnEventsChanged != null) OnEventsChanged();
                };
                Grid.SetColumn(del, 3);

                row.Children.Add(bar);
                row.Children.Add(tm);
                row.Children.Add(tl);
                row.Children.Add(del);
                _eventsPanel.Children.Add(row);
            }
        }

        private void LoadEvents()
        {
            _events.Clear();
            try
            {
                if (File.Exists(_eventsFile))
                {
                    foreach (var line in File.ReadAllLines(_eventsFile))
                    {
                        var p = line.Split('|');
                        if (p.Length >= 3) _events.Add(new CalEvent { DateKey = p[0], Time = p[1], Title = p[2] });
                    }
                }
            }
            catch { }
        }

        private void SaveEvents()
        {
            try
            {
                var lines = _events.Select(delegate(CalEvent e) { return e.DateKey + "|" + e.Time + "|" + e.Title; }).ToArray();
                File.WriteAllLines(_eventsFile, lines);
            }
            catch { }
        }
    }

    // 3. NOW PLAYING WIDGET (BOTTOM-LEFT)
    public class NowPlayingWindow : Window
    {
        private TextBlock _trackText;
        private TextBlock _artistText;

        public NowPlayingWindow(Rect workArea)
        {
            Title = "ZenGlass Now Playing";
            Width = 326;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            Topmost = false;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;

            BuildUi();
            Left = workArea.Left + 18;
            Top = workArea.Bottom - 168;

            SourceInitialized += delegate { NativeUtil.HideFromAltTab(this); };
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };
        }

        private void BuildUi()
        {
            var card = NativeUtil.MakeLiquidGlassCard(18, new Thickness(16, 12, 16, 14));
            var stack = new StackPanel();

            // Header
            var topRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var headL = new StackPanel { Orientation = Orientation.Horizontal };
            headL.Children.Add(new TextBlock { Text = "♪", Foreground = NativeUtil.B("#93C5FD"), FontSize = 13, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            headL.Children.Add(new TextBlock { Text = "Now Playing", Foreground = NativeUtil.B("#CBD5E1"), FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(headL, 0);
            topRow.Children.Add(headL);

            var hideBtn = new Button { Content = "×", Foreground = NativeUtil.B("#CBD5E1"), Background = NativeUtil.B("#1EFFFFFF"), BorderThickness = new Thickness(0), Width = 22, Height = 22, Cursor = Cursors.Hand };
            hideBtn.Click += delegate { Hide(); };
            Grid.SetColumn(hideBtn, 1);
            topRow.Children.Add(hideBtn);
            stack.Children.Add(topRow);

            // Main row: Album art + Title/Artist + Controls
            var mainGrid = new Grid();
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var art = new Border
            {
                Width = 42, Height = 42, CornerRadius = new CornerRadius(10),
                Background = new LinearGradientBrush(NativeUtil.C("#6366F1"), NativeUtil.C("#EC4899"), 135),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock { Text = "♫", Foreground = NativeUtil.B("#FFFFFF"), FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            Grid.SetColumn(art, 0);
            mainGrid.Children.Add(art);

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 8, 0) };
            _trackText = new TextBlock { Text = "Sin reproducción", Foreground = NativeUtil.B("#FFFFFF"), FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            _artistText = new TextBlock { Text = "Listo para reproducir", Foreground = NativeUtil.B("#94A3B8"), FontSize = 11.2, TextTrimming = TextTrimming.CharacterEllipsis };
            info.Children.Add(_trackText);
            info.Children.Add(_artistText);
            Grid.SetColumn(info, 1);
            mainGrid.Children.Add(info);

            var controls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var prev = MakeMediaBtn("⏮", false);
            prev.Click += delegate { NativeUtil.SendKey(NativeUtil.VK_MEDIA_PREV_TRACK); };
            var play = MakeMediaBtn("⏯", true);
            play.Margin = new Thickness(5, 0, 5, 0);
            play.Click += delegate { NativeUtil.SendKey(NativeUtil.VK_MEDIA_PLAY_PAUSE); };
            var next = MakeMediaBtn("⏭", false);
            next.Click += delegate { NativeUtil.SendKey(NativeUtil.VK_MEDIA_NEXT_TRACK); };
            controls.Children.Add(prev);
            controls.Children.Add(play);
            controls.Children.Add(next);
            Grid.SetColumn(controls, 2);
            mainGrid.Children.Add(controls);

            stack.Children.Add(mainGrid);

            // Volume bar row
            var volRow = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var muteB = MakeVolBtn("🔇");
            muteB.Click += delegate { NativeUtil.SendKey(NativeUtil.VK_VOLUME_MUTE); };
            Grid.SetColumn(muteB, 0);

            var volHint = new TextBlock { Text = "Volumen del sistema", Foreground = NativeUtil.B("#64748B"), FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
            Grid.SetColumn(volHint, 1);

            var volBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var vDown = MakeVolBtn("−");
            vDown.Click += delegate { NativeUtil.SendKey(NativeUtil.VK_VOLUME_DOWN); };
            var vUp = MakeVolBtn("+");
            vUp.Margin = new Thickness(4, 0, 0, 0);
            vUp.Click += delegate { NativeUtil.SendKey(NativeUtil.VK_VOLUME_UP); };
            volBtns.Children.Add(vDown);
            volBtns.Children.Add(vUp);
            Grid.SetColumn(volBtns, 2);

            volRow.Children.Add(muteB);
            volRow.Children.Add(volHint);
            volRow.Children.Add(volBtns);
            stack.Children.Add(volRow);

            card.Child = stack;
            Content = card;
        }

        private Button MakeMediaBtn(string txt, bool primary)
        {
            var b = new Button
            {
                Content = txt,
                Width = primary ? 32 : 26,
                Height = primary ? 32 : 26,
                Foreground = primary ? NativeUtil.B("#0F172A") : NativeUtil.B("#E2E8F0"),
                Background = primary ? NativeUtil.B("#FFFFFF") : NativeUtil.B("#1EFFFFFF"),
                BorderThickness = new Thickness(0),
                FontSize = primary ? 13 : 11,
                Cursor = Cursors.Hand
            };
            var tmpl = new ControlTemplate(typeof(Button));
            var bf = new FrameworkElementFactory(typeof(Border));
            bf.SetValue(Border.CornerRadiusProperty, new CornerRadius(primary ? 16 : 13));
            bf.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            bf.AppendChild(cp);
            tmpl.VisualTree = bf;
            b.Template = tmpl;
            return b;
        }

        private Button MakeVolBtn(string txt)
        {
            return new Button
            {
                Content = txt,
                Width = 24, Height = 20,
                Foreground = NativeUtil.B("#CBD5E1"),
                Background = NativeUtil.B("#1FFFFFFF"),
                BorderThickness = new Thickness(0),
                FontSize = 11,
                Cursor = Cursors.Hand
            };
        }

        public void UpdateTrack(string track, string artist)
        {
            _trackText.Text = track;
            _artistText.Text = artist;
        }
    }

    // 4. STUDY STATS & BAR CHART WINDOW (DAILY / WEEKLY / MONTHLY + HISTORY)
    public class StudyStatsWindow : Window
    {
        private readonly StudyTracker _study;
        private readonly CultureInfo _es = new CultureInfo("es-ES");
        private int _chartDays = 7;
        private TextBlock _todayVal;
        private TextBlock _weekVal;
        private TextBlock _monthVal;
        private TextBlock _streakVal;
        private Grid _chartGrid;
        private TextBlock _chartSub;
        private StackPanel _historyPanel;
        private Button _btn7d;
        private Button _btn30d;

        public StudyStatsWindow(StudyTracker study)
        {
            _study = study;
            Title = "ZenGlass — Estadísticas de Estudio";
            Width = 560;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            BuildUi();
            RefreshData();

            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };
            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { Hide(); e.Handled = true; }
            };
        }

        private void BuildUi()
        {
            var card = NativeUtil.MakeLiquidGlassCard(18, new Thickness(20, 16, 20, 18));
            var root = new StackPanel();

            // Header
            var head = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel();
            titleStack.Children.Add(new TextBlock
            {
                Text = "📊 Horas efectivas de estudio y trabajo",
                Foreground = NativeUtil.B("#FFFFFF"),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 16,
                FontWeight = FontWeights.Bold
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = "Acumulado diario, semanal y mensual · Focus Guard bloquea juegos y redes (YouTube permitido)",
                Foreground = NativeUtil.B("#94A3B8"),
                FontSize = 10.8
            });
            Grid.SetColumn(titleStack, 0);
            head.Children.Add(titleStack);

            var closeBtn = new Button
            {
                Content = "✕",
                Foreground = NativeUtil.B("#CBD5E1"),
                Background = NativeUtil.B("#1EFFFFFF"),
                BorderThickness = new Thickness(0),
                Width = 26, Height = 26,
                Cursor = Cursors.Hand
            };
            closeBtn.Click += delegate { Hide(); };
            Grid.SetColumn(closeBtn, 1);
            head.Children.Add(closeBtn);
            root.Children.Add(head);

            // 4 KPI Cards
            var kpiGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            for (int i = 0; i < 4; i++) kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            kpiGrid.Children.Add(MakeKpiCard("HOY", "#34D399", 0, out _todayVal));
            kpiGrid.Children.Add(MakeKpiCard("SEMANA (7D)", "#60A5FA", 1, out _weekVal));
            kpiGrid.Children.Add(MakeKpiCard("MES (30D)", "#C084FC", 2, out _monthVal));
            kpiGrid.Children.Add(MakeKpiCard("RACHA", "#FB923C", 3, out _streakVal));
            root.Children.Add(kpiGrid);

            // Chart Header & Toggle
            var chartCard = new Border
            {
                Background = NativeUtil.B("#16FFFFFF"),
                BorderBrush = NativeUtil.B("#24FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 10, 14, 12),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var chartStack = new StackPanel();

            var cHead = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            cHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _chartSub = new TextBlock
            {
                Text = "Gráfico últimos 7 días",
                Foreground = NativeUtil.B("#CBD5E1"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_chartSub, 0);
            cHead.Children.Add(_chartSub);

            var togglePanel = new StackPanel { Orientation = Orientation.Horizontal };
            _btn7d = MakeTabBtn("7 días", true);
            _btn7d.Click += delegate { _chartDays = 7; RefreshData(); };
            _btn30d = MakeTabBtn("30 días", false);
            _btn30d.Margin = new Thickness(6, 0, 0, 0);
            _btn30d.Click += delegate { _chartDays = 30; RefreshData(); };
            togglePanel.Children.Add(_btn7d);
            togglePanel.Children.Add(_btn30d);
            Grid.SetColumn(togglePanel, 1);
            cHead.Children.Add(togglePanel);
            chartStack.Children.Add(cHead);

            _chartGrid = new Grid { Height = 130 };
            chartStack.Children.Add(_chartGrid);
            chartCard.Child = chartStack;
            root.Children.Add(chartCard);

            // Recent Sessions History
            root.Children.Add(new TextBlock
            {
                Text = "HISTORIAL DE SESIONES RECIENTES",
                Foreground = NativeUtil.B("#94A3B8"),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(2, 0, 0, 6)
            });

            _historyPanel = new StackPanel();
            root.Children.Add(_historyPanel);

            card.Child = root;
            Content = card;
        }

        private Border MakeKpiCard(string label, string colorHex, int col, out TextBlock valBlock)
        {
            valBlock = new TextBlock
            {
                Text = "0h 00m",
                Foreground = NativeUtil.B(colorHex),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Code"),
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 3, 0, 0)
            };
            var b = new Border
            {
                Background = NativeUtil.B("#18FFFFFF"),
                BorderBrush = NativeUtil.B("#24FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(col == 0 ? 0 : 4, 0, col == 3 ? 0 : 4, 0),
                Child = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = label, Foreground = NativeUtil.B("#94A3B8"), FontSize = 9.5, FontWeight = FontWeights.Bold },
                        valBlock
                    }
                }
            };
            Grid.SetColumn(b, col);
            return b;
        }

        private Button MakeTabBtn(string txt, bool active)
        {
            return new Button
            {
                Content = txt,
                Foreground = active ? NativeUtil.B("#0F172A") : NativeUtil.B("#CBD5E1"),
                Background = active ? NativeUtil.B("#93C5FD") : NativeUtil.B("#1EFFFFFF"),
                BorderThickness = new Thickness(0),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(9, 3, 9, 3),
                Cursor = Cursors.Hand
            };
        }

        public void RefreshData()
        {
            _todayVal.Text = StudyTracker.FormatShort(_study.GetTodaySeconds());
            _weekVal.Text = StudyTracker.FormatShort(_study.GetWeekSeconds());
            _monthVal.Text = StudyTracker.FormatShort(_study.GetMonthSeconds());
            int streak = _study.GetStreakDays();
            _streakVal.Text = streak + (streak == 1 ? " día" : " días");

            _btn7d.Background = (_chartDays == 7) ? NativeUtil.B("#93C5FD") : NativeUtil.B("#1EFFFFFF");
            _btn7d.Foreground = (_chartDays == 7) ? NativeUtil.B("#0F172A") : NativeUtil.B("#CBD5E1");
            _btn30d.Background = (_chartDays == 30) ? NativeUtil.B("#93C5FD") : NativeUtil.B("#1EFFFFFF");
            _btn30d.Foreground = (_chartDays == 30) ? NativeUtil.B("#0F172A") : NativeUtil.B("#CBD5E1");
            _chartSub.Text = (_chartDays == 7) ? "Gráfico últimos 7 días (horas)" : "Gráfico últimos 30 días (horas)";

            // Render Bar Chart
            _chartGrid.Children.Clear();
            _chartGrid.ColumnDefinitions.Clear();

            var vals = new List<Tuple<DateTime, int>>();
            int maxSec = 3600; // at least 1h scale
            for (int i = _chartDays - 1; i >= 0; i--)
            {
                DateTime d = DateTime.Today.AddDays(-i);
                int sec = _study.GetSecondsForDate(d);
                if (sec > maxSec) maxSec = sec;
                vals.Add(Tuple.Create(d, sec));
            }

            var barGrad = new LinearGradientBrush(NativeUtil.C("#34D399"), NativeUtil.C("#60A5FA"), 90);
            for (int i = 0; i < vals.Count; i++)
            {
                _chartGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var item = vals[i];
                double frac = (double)item.Item2 / maxSec;
                double barH = Math.Max(item.Item2 > 0 ? 6.0 : 2.0, frac * 92.0);

                var colStack = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Bottom,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    ToolTip = item.Item1.ToString("ddd d MMM", _es) + ": " + StudyTracker.FormatShort(item.Item2)
                };

                if (_chartDays == 7 && item.Item2 > 0)
                {
                    colStack.Children.Add(new TextBlock
                    {
                        Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0}h", item.Item2 / 3600.0),
                        Foreground = NativeUtil.B("#94A3B8"),
                        FontSize = 9.5,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 0, 0, 3)
                    });
                }

                colStack.Children.Add(new Border
                {
                    Width = (_chartDays == 7) ? 26 : 8,
                    Height = barH,
                    CornerRadius = new CornerRadius(4, 4, 2, 2),
                    Background = (item.Item2 > 0) ? (System.Windows.Media.Brush)barGrad : NativeUtil.B("#24FFFFFF")
                });

                string lbl = (_chartDays == 7)
                    ? item.Item1.ToString("ddd", _es).Substring(0, 2).ToUpper()
                    : ((i % 5 == 0 || i == vals.Count - 1) ? item.Item1.Day.ToString() : "");

                colStack.Children.Add(new TextBlock
                {
                    Text = lbl,
                    Foreground = (item.Item1.Date == DateTime.Today) ? NativeUtil.B("#FFFFFF") : NativeUtil.B("#64748B"),
                    FontSize = 9.5,
                    FontWeight = (item.Item1.Date == DateTime.Today) ? FontWeights.Bold : FontWeights.Normal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 4, 0, 0)
                });

                Grid.SetColumn(colStack, i);
                _chartGrid.Children.Add(colStack);
            }

            // Render Recent Sessions
            _historyPanel.Children.Clear();
            var rec = _study.GetRecentSessions(6);
            if (rec.Count == 0)
            {
                _historyPanel.Children.Add(new TextBlock
                {
                    Text = "Aún no hay bloques guardados · Pulsa Fichar y al pausar (>30s) aparecerá aquí.",
                    Foreground = NativeUtil.B("#64748B"),
                    FontSize = 11.2,
                    Margin = new Thickness(2, 2, 0, 0)
                });
            }
            else
            {
                foreach (var s in rec)
                {
                    var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    row.Children.Add(new TextBlock
                    {
                        Text = s.DateKey + "   ·   " + s.StartTime + " – " + s.EndTime,
                        Foreground = NativeUtil.B("#CBD5E1"),
                        FontFamily = new System.Windows.Media.FontFamily("Cascadia Code"),
                        FontSize = 11
                    });

                    var dur = new TextBlock
                    {
                        Text = StudyTracker.FormatShort(s.Seconds),
                        Foreground = NativeUtil.B("#34D399"),
                        FontFamily = new System.Windows.Media.FontFamily("Cascadia Code"),
                        FontSize = 11,
                        FontWeight = FontWeights.Bold
                    };
                    Grid.SetColumn(dur, 1);
                    row.Children.Add(dur);

                    _historyPanel.Children.Add(new Border
                    {
                        Background = NativeUtil.B("#14FFFFFF"),
                        CornerRadius = new CornerRadius(7),
                        Padding = new Thickness(10, 5, 10, 5),
                        Margin = new Thickness(0, 2, 0, 2),
                        Child = row
                    });
                }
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
            _mutex = new Mutex(true, "ZenGlass_SingleInstance_Mutex", out createdNew);
            if (!createdNew) return;

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            app.Startup += delegate
            {
                // Study clock-in tracker shared across all screens
                var study = new StudyTracker();
                var statsWin = new StudyStatsWindow(study);
                int tickCount = 0;
                string lastBlockAlert = "";
                DateTime lastBlockAlertUtc = DateTime.MinValue;

                Action openStats = delegate
                {
                    statsWin.RefreshData();
                    statsWin.Show();
                    statsWin.Activate();
                };

                // Top pill appears ALWAYS ON TOP on ALL monitors
                var pills = new List<TopPillWindow>();
                foreach (var scr in Forms.Screen.AllScreens)
                {
                    pills.Add(new TopPillWindow(NativeUtil.GetWorkAreaDip(scr)));
                }

                // Calendar and Now Playing appear ONLY on Primary monitor
                Rect primaryWa = NativeUtil.GetWorkAreaDip(Forms.Screen.PrimaryScreen);
                var cal = new CalendarWidgetWindow(primaryWa);
                var media = new NowPlayingWindow(primaryWa);

                var tray = new Forms.NotifyIcon();
                tray.Icon = SystemIcons.Application;
                tray.Text = "ZenGlass — Widgets Liquid Glass";
                tray.Visible = true;
                var menu = new Forms.ContextMenuStrip();
                menu.Items.Add("Fichar / Pausar estudio", null, delegate { app.Dispatcher.Invoke(delegate { study.Toggle(); }); });
                menu.Items.Add("Estadísticas e historial de estudio", null, delegate { app.Dispatcher.Invoke(openStats); });
                menu.Items.Add(new Forms.ToolStripSeparator());
                menu.Items.Add("Mostrar / Ocultar Píldoras", null, delegate
                {
                    app.Dispatcher.Invoke(delegate
                    {
                        bool anyVis = pills.Any(delegate(TopPillWindow w) { return w.IsVisible; });
                        foreach (var w in pills) { if (anyVis) w.Hide(); else w.Show(); }
                    });
                });
                menu.Items.Add("Mostrar / Ocultar Calendario", null, delegate { app.Dispatcher.Invoke(delegate { if (cal.IsVisible) cal.Hide(); else cal.Show(); }); });
                menu.Items.Add("Mostrar / Ocultar Now Playing", null, delegate { app.Dispatcher.Invoke(delegate { if (media.IsVisible) media.Hide(); else media.Show(); }); });
                menu.Items.Add(new Forms.ToolStripSeparator());
                menu.Items.Add("Salir", null, delegate
                {
                    study.FlushIfRunning();
                    tray.Visible = false;
                    tray.Dispose();
                    app.Dispatcher.Invoke(delegate { app.Shutdown(); });
                });
                tray.ContextMenuStrip = menu;

                string tasksFile = @"C:\Users\zeus1\.gemini\antigravity\scratch\windows-tuning\hud\hud_tasks.txt";

                Action refreshAll = delegate
                {
                    tickCount++;
                    if (tickCount % 30 == 0) study.FlushIfRunning();

                    // Focus Guard: block games & entertainment tabs while clocked in (YouTube allowed)
                    if (study.IsRunning)
                    {
                        string blocked = FocusGuard.Enforce();
                        if (!string.IsNullOrEmpty(blocked))
                        {
                            lastBlockAlert = blocked;
                            lastBlockAlertUtc = DateTime.UtcNow;
                        }
                    }

                    string artist;
                    string track = NativeUtil.DetectNowPlaying(out artist);
                    bool playing = (track != "Sin reproducción");
                    string nextEv = cal.GetNextTodayEventSummary();

                    var notifs = cal.GetTodayNotifications();
                    if (!string.IsNullOrEmpty(lastBlockAlert) && (DateTime.UtcNow - lastBlockAlertUtc).TotalSeconds < 20)
                    {
                        notifs.Insert(0, lastBlockAlert);
                    }
                    else if (study.IsRunning)
                    {
                        notifs.Insert(0, "🛡 Focus Guard activo: juegos y redes bloqueados (YouTube permitido)");
                    }
                    if (playing) notifs.Insert(0, "♪ Sonando: " + track + " (" + artist + ")");
                    try
                    {
                        if (File.Exists(tasksFile))
                        {
                            int pending = File.ReadAllLines(tasksFile).Count(delegate(string l) { return l.StartsWith("0|"); });
                            if (pending > 0) notifs.Add("✓ Tienes " + pending + " tarea(s) pendiente(s) en ZenHUD");
                        }
                    }
                    catch { }

                    foreach (var p in pills) p.UpdateDisplay(track, artist, nextEv, playing, notifs, study);
                    media.UpdateTrack(track, artist);
                    if (statsWin.IsVisible) statsWin.RefreshData();
                };

                foreach (var p in pills)
                {
                    p.OnToggleStudy = delegate { study.Toggle(); refreshAll(); };
                    p.OnResetStudy = delegate { study.ResetToday(); refreshAll(); };
                    p.OnOpenStats = openStats;
                }

                cal.OnEventsChanged = refreshAll;
                refreshAll();

                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(950) };
                timer.Tick += delegate { refreshAll(); };
                timer.Start();

                app.Exit += delegate { study.FlushIfRunning(); };

                foreach (var p in pills) p.Show();
                cal.Show();
                media.Show();
            };

            app.Run();
        }
    }
}
