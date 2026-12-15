using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace UBM.App.Ui;

/// <summary>Construit automatiquement un panneau d'édition (réel, lié à l'objet) pour un objet de réglages ; chaque paramètre est documenté.</summary>
public static class PropertyPanel
{
    public static UIElement Build(object obj, string section, Action onChanged, Dictionary<string, string[]>? choices = null, string[]? only = null)
    {
        var root = new StackPanel();
        foreach (var p in obj.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!p.CanRead || !p.CanWrite || (only != null && !only.Contains(p.Name))) continue;
            var key = $"{section}.{p.Name}"; UIElement? editor = null; var t = p.PropertyType;
            if (t == typeof(bool)) editor = UiK.Check(p.Name, (bool)p.GetValue(obj)!, v => { p.SetValue(obj, v); onChanged(); });
            else if (t == typeof(int) || t == typeof(double))
            {
                var tb = default(TextBox);
                tb = UiK.Input(Convert.ToString(p.GetValue(obj), CultureInfo.InvariantCulture) ?? "", s =>
                {
                    if (t == typeof(int) ? int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var iv) : double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var dv))
                    { p.SetValue(obj, t == typeof(int) ? int.Parse(s, CultureInfo.InvariantCulture) : double.Parse(s, CultureInfo.InvariantCulture)); tb!.BorderBrush = UiK.Border; onChanged(); }
                    else { tb!.BorderBrush = UiK.Danger; }
                }, 120);
                editor = Labeled(p.Name, tb);
            }
            else if (t == typeof(string))
            {
                if (choices != null && choices.TryGetValue(key, out var opts)) editor = Labeled(p.Name, UiK.Choice(opts, (string?)p.GetValue(obj) ?? "", v => { p.SetValue(obj, v); onChanged(); }));
                else editor = Labeled(p.Name, UiK.Input((string?)p.GetValue(obj) ?? "", s => { p.SetValue(obj, s); onChanged(); }, 240));
            }
            else if (t == typeof(Dictionary<string, double>)) editor = WeightsEditor((Dictionary<string, double>)p.GetValue(obj)!, p.Name, onChanged);
            if (editor == null) continue;
            var block = new StackPanel { Margin = new Thickness(0, 0, 0, 12) }; block.Children.Add(editor);
            var doc = Docs.Get(key); if (doc.Length > 0) block.Children.Add(UiK.Label(doc, 11.5, UiK.Muted));
            root.Children.Add(block);
        }
        return root;
    }

    private static UIElement Labeled(string name, UIElement editor) { var s = new StackPanel(); s.Children.Add(UiK.Label(name, 12.5, UiK.Text, true)); editor.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 3)); s.Children.Add(editor); return s; }

    private static UIElement WeightsEditor(Dictionary<string, double> d, string name, Action changed)
    {
        var host = new StackPanel(); var list = new StackPanel();
        void Render()
        {
            list.Children.Clear();
            foreach (var k in d.Keys.OrderBy(x => x).ToList())
            {
                var key = k;
                list.Children.Add(UiK.Row(UiK.Label(key, 13, null, false, false), new Border { Width = 10 },
                    UiK.Input(d[key].ToString(CultureInfo.InvariantCulture), s => { if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) { d[key] = v; changed(); } }, 80),
                    new Border { Width = 8 }, UiK.Btn("✕", () => { d.Remove(key); changed(); Render(); }, UiK.Danger)));
            }
        }
        Render(); string nk = ""; double nv = 10;
        var addRow = UiK.Row(UiK.Input("", s => nk = s, 140), new Border { Width = 8 }, UiK.Input("10", s => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out nv), 70), new Border { Width = 8 },
            UiK.Btn("+", () => { if (!string.IsNullOrWhiteSpace(nk)) { d[nk.Trim()] = nv; changed(); Render(); } }, UiK.Ok));
        host.Children.Add(UiK.Label(name, 12.5, UiK.Text, true)); host.Children.Add(list); host.Children.Add(addRow); return host;
    }
}
