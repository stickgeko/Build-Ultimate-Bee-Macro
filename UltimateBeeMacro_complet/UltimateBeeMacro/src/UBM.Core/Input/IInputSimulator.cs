namespace UBM.Core.Input;

public enum MouseButton { Left, Right, Middle }

/// <summary>
/// Abstraction de la simulation d'entrées. L'implémentation Windows (SendInput) vit dans le projet UBM.Windows.
/// Aucune injection dans le processus du jeu : uniquement des entrées clavier/souris système.
/// </summary>
public interface IInputSimulator
{
    void KeyDown(string key);
    void KeyUp(string key);
    void MouseDown(MouseButton button);
    void MouseUp(MouseButton button);
    void MouseMoveRelative(int dx, int dy);
    /// <summary>Relâche toutes les touches/boutons actuellement enfoncés (utilisé par l'arrêt d'urgence).</summary>
    void ReleaseAll();
}

/// <summary>Implémentation de test/simulation : enregistre les événements, n'envoie rien au système.</summary>
public sealed class RecordingInputSimulator : IInputSimulator
{
    private readonly HashSet<string> _down = new();
    public List<string> Events { get; } = new();
    public IReadOnlyCollection<string> CurrentlyDown => _down;
    public void KeyDown(string key) { _down.Add("k:" + key); Events.Add("kd:" + key); }
    public void KeyUp(string key) { _down.Remove("k:" + key); Events.Add("ku:" + key); }
    public void MouseDown(MouseButton b) { _down.Add("m:" + b); Events.Add("md:" + b); }
    public void MouseUp(MouseButton b) { _down.Remove("m:" + b); Events.Add("mu:" + b); }
    public void MouseMoveRelative(int dx, int dy) => Events.Add($"mm:{dx},{dy}");
    public void ReleaseAll() { _down.Clear(); Events.Add("releaseAll"); }
}
