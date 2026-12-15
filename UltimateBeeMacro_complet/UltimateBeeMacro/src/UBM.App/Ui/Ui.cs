using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace UBM.App.Ui;

/// <summary>Petite bibliothèque d'éléments d'interface (thème sombre, accents bleu électrique et violet).</summary>
public static class UiK
{
    public static SolidColorBrush B(string hex) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }
    public static readonly Brush Bg = B("#0E1016"), Panel = B("#161922"), Panel2 = B("#1E2230"), Border = B("#2A2F42"), Text = B("#E8EAF2"), Muted = B("#8B91A8");
    public static readonly Brush Blue = B("#2F6BFF"), Violet = B("#8B5CF6"), Danger = B("#E5484D"), Ok = B("#30A46C"), Warn = B("#F5A524");
    public static Brush Accent(string name) => name == "Violet" ? Violet : Blue;

    private const string Ns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
    private static readonly ControlTemplate BtnTpl = (ControlTemplate)XamlReader.Parse(
        $"<ControlTemplate {Ns} TargetType='Button'><Border x:Name='b' Background='{{TemplateBinding Background}}' CornerRadius='6' Padding='{{TemplateBinding Padding}}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.82'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.35'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");

    public static TextBlock Label(string t, double size = 13, Brush? fg = null, bool bold = false, bool wrap = true) => new()
    { Text = t, FontSize = size, Foreground = fg ?? Text, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center };

    public static Button Btn(string text, Action click, Brush? bg = null)
    {
        var b = new Button { Content = text, Background = bg ?? Blue, Foreground = Brushes.White, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 8), BorderThickness = new Thickness(0), Template = BtnTpl, Cursor = System.Windows.Input.Cursors.Hand, FontSize = 13 };
        b.Click += (_, _) => click(); return b;
    }

    public static TextBox Input(string value, Action<string> onCommit, double width = 180)
    {
        var t = new TextBox { Text = value, Width = width, Background = Panel2, Foreground = Text, CaretBrush = Text, BorderBrush = Border, Padding = new Thickness(6, 4, 6, 4), HorizontalAlignment = HorizontalAlignment.Left, SelectionBrush = Violet };
        t.LostFocus += (_, _) => onCommit(t.Text);
        t.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) onCommit(t.Text); };
        return t;
    }

    public static Border Card(UIElement child, string? title = null)
    {
        var sp = new StackPanel();
        if (title != null) sp.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Text, Margin = new Thickness(0, 0, 0, 10) });
        sp.Children.Add(child);
        return new Border { Background = Panel, BorderBrush = Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 14), Child = sp };
    }

    public static StackPanel V(params UIElement[] c) { var s = new StackPanel(); foreach (var x in c) s.Children.Add(x); return s; }
    public static WrapPanel Row(params UIElement[] c) { var s = new WrapPanel { Orientation = Orientation.Horizontal }; foreach (var x in c) s.Children.Add(x); return s; }

    /// <summary>Sélecteur à choix unique (boutons) : évite les ComboBox au rendu clair incompatible avec le thème sombre.</summary>
    public static WrapPanel Choice(IEnumerable<string> options, string current, Action<string> onChange)
    {
        var panel = new WrapPanel(); var buttons = new List<Button>();
        void Paint(string sel) { foreach (var b in buttons) b.Background = (string)b.Content == sel ? Blue : Panel2; }
        foreach (var o in options)
        {
            var opt = o; var b = new Button { Content = o, Foreground = Brushes.White, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 6, 6), BorderThickness = new Thickness(0), Template = BtnTpl, Cursor = System.Windows.Input.Cursors.Hand };
            b.Click += (_, _) => { Paint(opt); onChange(opt); }; buttons.Add(b); panel.Children.Add(b);
        }
        Paint(current); return panel;
    }

    public static CheckBox Check(string text, bool value, Action<bool> onChange)
    {
        var c = new CheckBox { Content = text, IsChecked = value, Foreground = Text, Margin = new Thickness(0, 4, 0, 4) };
        c.Checked += (_, _) => onChange(true); c.Unchecked += (_, _) => onChange(false); return c;
    }

    public static Brush StatusBrush(string s) => s switch { "Running" or "Ready" => Ok, "Paused" or "NeedsCalibration" or "Recovering" => Warn, "Faulted" or "Error" or "NotImplemented" => Danger, _ => Muted };

    public static UIElement Badge(string text, Brush bg) => new Border { Background = bg, CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = text, Foreground = Brushes.White, FontSize = 11 } };
}

/// <summary>Courbe temps réel (Dashboard).</summary>
public sealed class Spark : Canvas
{
    private readonly Queue<double> _v = new(); private readonly Polyline _line = new() { Stroke = UiK.Violet, StrokeThickness = 2 };
    public int Capacity { get; set; } = 90; public double MaxValue { get; set; } = 100;
    public Spark() { Height = 70; Background = UiK.Panel2; ClipToBounds = true; Children.Add(_line); SizeChanged += (_, _) => Redraw(); }
    public void Push(double v) { _v.Enqueue(v); while (_v.Count > Capacity) _v.Dequeue(); Redraw(); }
    private void Redraw()
    {
        if (ActualWidth <= 0) return; var pts = new PointCollection(); int i = 0; double max = Math.Max(MaxValue, _v.DefaultIfEmpty(1).Max());
        foreach (var v in _v) { pts.Add(new Point(i * ActualWidth / Math.Max(1, Capacity - 1), Height - v / max * (Height - 6) - 3)); i++; }
        _line.Points = pts;
    }
}
