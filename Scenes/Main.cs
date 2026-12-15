using Godot;

public partial class Main : Node3D
{
    private InteractionHud _hud;
    private LevelManager _levels;
    private StoryDirector _story;
    private FirstPersonPlayer _player;
    private string _reading;

    public override void _Ready()
    {
        _levels = GetNode<LevelManager>("LevelManager");
        _hud = GetNode<InteractionHud>("InteractionHud");
        _player = GetNode<FirstPersonPlayer>("Player");
        _story = GetNode<StoryDirector>("StoryDirector");
        var controller = _player.GetNode<InteractionController>("InteractionController");
        controller.PromptChanged += _hud.SetPrompt;
        controller.Triggered += OnInteraction;
        _story.Subtitle += _hud.Notify;
        _story.Start(_levels);
        _levels.LayoutLoaded += RestoreInteractions;
        RestoreInteractions();
    }

    private void RestoreInteractions()
    {
        _reading = null;
        _player.Reading = false;
        _hud.Clear();
        foreach (var node in _levels.FindChildren("*", "Area3D", true, false))
        {
            if (node is not Interactable area) continue;
            if (area.GetParent() is Pickup pickup && _story.HasItem(area.Id))
                pickup.HideCollected();
            if (area.Mode == Interactable.InteractionMode.Automatic && area.OneShot && _story.HasEvent(area.Id))
                area.Enabled = false;
        }
    }

    private void OnInteraction(Interactable area)
    {
        if (area.GetParent() is Pickup pickup)
            Collect(pickup, area.Id);
        else if (area.Mode == Interactable.InteractionMode.Automatic)
        {
            _hud.Notify(area.Prompt);
            _story.Report(StoryEvent.AreaEntered, area.Id);
        }
        else
            _story.Report(StoryEvent.Interacted, area.Id);
    }

    private void Collect(Pickup pickup, string id)
    {
        pickup.HideCollected();
        _story.Report(StoryEvent.ItemCollected, id);
        if (string.IsNullOrEmpty(pickup.Body))
        {
            _hud.Notify($"已获得　{pickup.ItemName}");
            return;
        }
        _reading = id;
        _player.Reading = true;
        _hud.ShowDocument(pickup.ItemName, pickup.Body);
    }

    public override void _Input(InputEvent e)
    {
        if (_reading == null || !(e.IsActionPressed("interact") ||
            e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })) return;
        GetViewport().SetInputAsHandled();
        string id = _reading;
        _reading = null;
        _player.Reading = false;
        _hud.Clear();
        _story.Report(StoryEvent.ItemRead, id);
    }
}
