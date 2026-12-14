using Godot;
using System.Collections.Generic;

public partial class Main : Node3D
{
    [Signal] public delegate void ItemCollectedEventHandler(string id);
    [Signal] public delegate void StoryEventReachedEventHandler(string id);

    private readonly HashSet<string> _items = new();
    private readonly HashSet<string> _events = new();
    private InteractionHud _hud;
    private LevelManager _levels;

    public bool HasItem(string id) => _items.Contains(id);
    public bool HasStoryEvent(string id) => _events.Contains(id);

    public override void _Ready()
    {
        _levels = GetNode<LevelManager>("LevelManager");
        _hud = GetNode<InteractionHud>("InteractionHud");
        var controller = GetNode<InteractionController>("Player/InteractionController");
        controller.PromptChanged += _hud.SetPrompt;
        _levels.LevelChanged += RestoreInteractions;
        RestoreInteractions(_levels.Current?.Id);
    }

    private void RestoreInteractions(string levelId)
    {
        _hud.Clear();
        foreach (var node in _levels.FindChildren("*", "Area3D", true, false))
        {
            if (node is not Interactable area) continue;
            if (area.GetParent() is Pickup pickup)
            {
                if (HasItem(area.Id)) pickup.HideCollected();
                else area.Interacted += () => Collect(pickup, area);
            }
            else if (area.Mode == Interactable.InteractionMode.Automatic)
            {
                if (area.OneShot && HasStoryEvent(area.Id)) area.Enabled = false;
                area.Interacted += () =>
                {
                    _events.Add(area.Id);
                    _hud.Notify(area.Prompt);
                    EmitSignal(SignalName.StoryEventReached, area.Id);
                };
            }
        }
    }

    private void Collect(Pickup pickup, Interactable area)
    {
        pickup.HideCollected();
        if (!_items.Add(area.Id)) return;
        _hud.Notify($"已获得　{pickup.ItemName}");
        EmitSignal(SignalName.ItemCollected, area.Id);
    }
}
