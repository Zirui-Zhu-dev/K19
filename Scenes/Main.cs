using Godot;

/// <summary>
/// 连接玩家交互、剧情和界面，区分拾取、阅读完成与普通交互，向剧情系统报告对应事件。
/// </summary>
public partial class Main : Node3D
{
    private InteractionHud _hud;
    private HandOverlay _hands;
    private LevelManager _levels;
    private StoryDirector _story;
    private FirstPersonPlayer _player;
    private string _reading;

    public override void _Ready()
    {
        _levels = GetNode<LevelManager>("LevelManager");
        _hands = GetNode<HandOverlay>("HandOverlay");
        _hud = GetNode<InteractionHud>("InteractionHud");
        _player = GetNode<FirstPersonPlayer>("Player");
        _story = GetNode<StoryDirector>("StoryDirector");
        var controller = _player.GetNode<InteractionController>("InteractionController");
        controller.PromptChanged += _hud.SetPrompt;
        controller.Triggered += OnInteraction;
        _story.LeftHandRequested += _hands.ShowLeft;
        _story.Subtitle += _hud.Notify;
        _story.NodeEntered += _ => ShowStoryCard();
        NeuralView neural = null;
        if (int.TryParse(OS.GetEnvironment("K19_LIVE_PORT"), out int port))
        {
            neural = new NeuralView { Name = "NeuralView" };
            AddChild(neural);
            neural.Bind(port, _player, _story, _levels);
        }
        _story.Start(_levels);
        if (neural != null)
        {
            _levels.DoorCrossed += id => neural.Reset("cross." + id);
            neural.Reset("start");
        }
        _levels.LayoutLoaded += RestoreInteractions;
    }

    private void ShowStoryCard()
    {
        var node = _story.Current;
        _player.WatchingCard = node.Ending || node.CardText.Length > 0;
        _hud.ShowCard(node);
    }

    /// <summary>重载后场景里的物件都是新实例。根据本轮记录隐藏已拾取物品，禁用已触发的一次性区域。</summary>
    private void RestoreInteractions()
    {
        _reading = null;
        _player.Reading = false;
        _hud.Clear();
        _hands.Clear();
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
        // 先取交互瞬间的外观。触碰水兵会在同一次 Report 中改变蓝火标记。
        _hands.PlayRight(area.RightHand, _story.Current.Outfit, _story.HasFlag("blue_fire"));
        if (area.GetParent() is Pickup pickup)
            Collect(pickup, area.Id);
        else if (area.Mode == Interactable.InteractionMode.Automatic)
        {
            if (area.Prompt.Length > 0) _hud.Notify(area.Prompt);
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
        if (_story.Current.Ending && e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Enter })
        {
            GetViewport().SetInputAsHandled();
            _story.RestartAt(_story.Nodes[0].Id);
            return;
        }
        if (_reading == null || !(e.IsActionPressed("interact") ||
            e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })) return;
        // 先消费关闭阅读面板的按键，避免同一次按键又触发附近的交互点或释放鼠标。
        GetViewport().SetInputAsHandled();
        string id = _reading;
        _reading = null;
        _player.Reading = false;
        _hud.Clear();
        _story.Report(StoryEvent.ItemRead, id);
    }
}
