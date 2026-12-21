using Godot;
using System.Collections.Generic;

/// <summary>
/// 管理玩家附近的交互点。按键时选最近的手动目标，自动区域每次进入最多触发一次。
/// </summary>
public partial class InteractionController : Node
{
    [Signal] public delegate void TriggeredEventHandler(Interactable area);
    [Signal] public delegate void PromptChangedEventHandler(string text);

    private readonly List<Interactable> _nearby = new();
    private readonly HashSet<Interactable> _firedThisVisit = new();
    private FirstPersonPlayer _player;
    private string _prompt = "";

    public override void _Ready() => _player = GetParent<FirstPersonPlayer>();

    internal void Register(Interactable area)
    {
        if (!_nearby.Contains(area)) _nearby.Add(area);
    }

    internal void Unregister(Interactable area)
    {
        _nearby.Remove(area);
        _firedThisVisit.Remove(area);
        if (_nearby.Count == 0 && _prompt.Length != 0 && IsInsideTree()) UpdatePrompt();
    }

    internal Interactable Nearest()
    {
        Interactable nearest = null;
        float best = float.PositiveInfinity;
        foreach (var area in _nearby)
        {
            if (!area.Available || area.Mode != Interactable.InteractionMode.Manual) continue;
            float distance = _player.GlobalPosition.DistanceSquaredTo(area.GlobalPosition);
            if (distance >= best) continue;
            best = distance;
            nearest = area;
        }
        return nearest;
    }

    public override void _PhysicsProcess(double delta)
    {
        // 把自动触发留到物理帧处理，避免在 BodyEntered 回调中卸载整个房间。
        foreach (var area in _nearby)
        {
            if (area.Mode != Interactable.InteractionMode.Automatic || !area.Available ||
                !_firedThisVisit.Add(area)) continue;
            Trigger(area);
            break;
        }
        UpdatePrompt();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("interact") || !_player.GameplayInputEnabled) return;
        var area = Nearest();
        if (area == null) return;
        GetViewport().SetInputAsHandled();
        Trigger(area);
        UpdatePrompt();
    }

    private void Trigger(Interactable area)
    {
        area.Activate();
        EmitSignal(SignalName.Triggered, area);
    }

    private void UpdatePrompt()
    {
        string next = _player.GameplayInputEnabled ? Nearest()?.Prompt ?? "" : "";
        if (next == _prompt) return;
        _prompt = next;
        EmitSignal(SignalName.PromptChanged, next);
    }
}
