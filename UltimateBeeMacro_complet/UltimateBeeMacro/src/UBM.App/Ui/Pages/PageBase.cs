using System.Windows;
using System.Windows.Controls;

namespace UBM.App.Ui.Pages;

public abstract class PageBase
{
    protected readonly AppHost H;
    protected PageBase(AppHost host) { H = host; }
    public abstract string Title { get; }
    public abstract UIElement Build();
    /// <summary>Appelé périodiquement (500 ms) tant que la page est affichée.</summary>
    public virtual void Refresh() { }
    protected UIElement Header(string title, string subtitle) => UiK.V(UiK.Label(title, 24, UiK.Text, true), new Border { Height = 4 }, UiK.Label(subtitle, 12.5, UiK.Muted), new Border { Height = 16 });
    protected void Changed() => H.SaveCurrent();
    protected UIElement Unavailable(string text) => UiK.Card(UiK.Row(UiK.Badge(Loc.L("Non disponible", "Not available"), UiK.Danger), UiK.Label(text, 13, UiK.Muted)));
}
