using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using UBM.App.Ui;
using UBM.App.Ui.Pages;

namespace UBM.App;

public sealed class MainWindow : Window
{
    private readonly AppHost _h = new();
    private readonly ContentControl _content = new(); private readonly StackPanel _nav = new(); private readonly TextBlock _banner = new() { Foreground = Brushes.White, Padding = new Thickness(12, 6, 12, 6), Visibility = Visibility.Collapsed };
    private readonly Border _bannerHost = new() { Background = UiK.Violet, Visibility = Visibility.Collapsed };
    private List<PageBase> _pages = new(); private PageBase? _shown; private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private HwndSource? _src;
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr h, int id);

    public MainWindow()
    {
        Loc.Lang = _h.Settings.Language; Title = "Ultimate Bee Macro"; Width = 1180; Height = 760; MinWidth = 900; MinHeight = 600; Background = UiK.Bg;
        var grid = new Grid(); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) }); grid.ColumnDefinitions.Add(new ColumnDefinition());
        var side = new Border { Background = UiK.Panel, BorderBrush = UiK.Border, BorderThickness = new Thickness(0, 0, 1, 0), Child = new DockPanel() };
        var logo = new StackPanel { Margin = new Thickness(16, 18, 16, 14) }; logo.Children.Add(new TextBlock { Text = "ULTIMATE", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = UiK.Blue }); logo.Children.Add(new TextBlock { Text = "BEE MACRO", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = UiK.Violet });
        DockPanel.SetDock(logo, Dock.Top); ((DockPanel)side.Child).Children.Add(logo); ((DockPanel)side.Child).Children.Add(new ScrollViewer { Content = _nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var right = new DockPanel(); _bannerHost.Child = _banner; DockPanel.SetDock(_bannerHost, Dock.Top); right.Children.Add(_bannerHost); right.Children.Add(_content);
        Grid.SetColumn(right, 1); grid.Children.Add(side); grid.Children.Add(right); Content = grid;

        _h.Notified += (src, msg) => Dispatcher.BeginInvoke(() => ShowBanner($"{src} : {msg}"));
        BuildPages(); _timer.Tick += (_, _) => { try { _shown?.Refresh(); } catch (Exception e) { _h.Log.Error("UI", e.Message); } }; _timer.Start();
        Closing += OnClosing; SourceInitialized += (_, _) => { _src = (HwndSource)PresentationSource.FromVisual(this); _src.AddHook(Hook); RegisterHotkeys(); };
    }

    private void BuildPages()
    {
        _pages = new List<PageBase> { new DashboardPage(_h), new MacroPage(_h), new FieldPage(_h), new SprinklerPage(_h), new PlanterPage(_h), new TokenPage(_h), new QuestPage(_h), new CombatPage(_h), new HivePage(_h), new AutomationPage(_h), new VisionPage(_h), new StatsPage(_h), new ProfilePage(_h), null!, new LogPage(_h) };
        _pages[13] = new SettingsPage(_h, () => { var idx = _pages.IndexOf(_shown!); BuildPages(); Show(_pages[Math.Max(0, idx)]); }, RegisterHotkeys);
        _nav.Children.Clear();
        foreach (var p in _pages) { var page = p; var b = new Button { Content = "  " + page.Title, HorizontalContentAlignment = HorizontalAlignment.Left, Background = Brushes.Transparent, Foreground = UiK.Text, BorderThickness = new Thickness(0), Padding = new Thickness(14, 9, 14, 9), FontSize = 13.5, Cursor = Cursors.Hand }; b.Click += (_, _) => Show(page); _nav.Children.Add(b); }
        Show(_pages[0]);
    }

    private void Show(PageBase page)
    {
        _shown = page; var stack = new StackPanel { Margin = new Thickness(26, 22, 26, 22), MaxWidth = 980, HorizontalAlignment = HorizontalAlignment.Left };
        try { stack.Children.Add(page.Build()); page.Refresh(); } catch (Exception e) { _h.Log.Error("UI", $"{page.Title}: {e}"); stack.Children.Add(UiK.Label("Erreur d'affichage : " + e.Message, 13, UiK.Danger)); }
        _content.Content = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        for (int i = 0; i < _nav.Children.Count; i++) ((Button)_nav.Children[i]).Background = _pages[i] == page ? UiK.Panel2 : Brushes.Transparent;
    }

    private DispatcherTimer? _bannerTimer;
    private void ShowBanner(string text)
    {
        _banner.Text = text; _banner.Visibility = Visibility.Visible; _bannerHost.Visibility = Visibility.Visible; _bannerTimer?.Stop();
        _bannerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; _bannerTimer.Tick += (_, _) => { _bannerHost.Visibility = Visibility.Collapsed; _bannerTimer!.Stop(); }; _bannerTimer.Start();
    }

    private void RegisterHotkeys()
    {
        if (_src == null) return; var h = _src.Handle;
        foreach (var id in new[] { 1, 2, 3, 4 }) UnregisterHotKey(h, id);
        void Reg(int id, string key) { if (Enum.TryParse<Key>(key, true, out var k)) { if (!RegisterHotKey(h, id, 0, (uint)KeyInterop.VirtualKeyFromKey(k))) _h.Log.Warn("Hotkeys", $"Raccourci {key} indisponible (déjà utilisé ?)"); } else _h.Log.Warn("Hotkeys", $"Touche inconnue : {key}"); }
        Reg(1, _h.Settings.HotkeyStart); Reg(2, _h.Settings.HotkeyPause); Reg(3, _h.Settings.HotkeyStop); Reg(4, _h.Settings.HotkeyEmergency);
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == 0x0312)
        {
            switch (w.ToInt32())
            {
                case 1: _h.Start(); break;
                case 2: _h.Pause(); break;
                case 3: _ = _h.StopAsync(); break;
                case 4: _h.EmergencyStop(); break;     // synchrone : relâche tout immédiatement
            }
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void OnClosing(object? s, System.ComponentModel.CancelEventArgs e)
    {
        _timer.Stop(); try { _h.EmergencyStop(); } catch { } _h.StopVision(); _h.SaveAll();
        if (_src != null) { foreach (var id in new[] { 1, 2, 3, 4 }) UnregisterHotKey(_src.Handle, id); }
    }
}
