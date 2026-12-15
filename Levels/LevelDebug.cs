using Godot;
using System.Linq;

/// <summary>
/// F1 调试面板，显示玩家位姿和剧情进度，支持重载房间及跳转到指定节点。
/// </summary>
public partial class LevelDebug : CanvasLayer
{
    private LevelManager _levels;
    private FirstPersonPlayer _player;
    private Camera3D _camera;
    private OptionButton _selector;
    private Label _pose;
    private StoryDirector _story;
    private Label _status;

    public override void _Ready()
    {
        _levels = GetNode<LevelManager>("../LevelManager");
        _player = GetNode<FirstPersonPlayer>("../Player");
        _camera = _player.GetNode<Camera3D>("Camera3D");
        _pose = GetNode<Label>("Panel/Stack/Pose");
        _selector = GetNode<OptionButton>("Panel/Stack/Selector");
        _story = GetNode<StoryDirector>("../StoryDirector");
        _status = GetNode<Label>("Panel/Stack/StoryStatus");
        var nodes = GetNode<OptionButton>("Panel/Stack/Nodes");
        _story.NodeEntered += id =>
        {
            nodes.Clear();
            foreach (var node in _story.Nodes)
            {
                nodes.AddItem($"{node.Id}   {node.Title}");
                if (node.Id == id) nodes.Select(nodes.ItemCount - 1);
            }
        };
        GetNode<Button>("Panel/Stack/Jump").Pressed += () =>
        {
            if (nodes.Selected >= 0) _story.RestartAt(_story.Nodes[nodes.Selected].Id);
        };
        GetNode<Button>("Panel/Stack/Restart").Pressed += () =>
        {
            if (_story.Nodes.Count > 0) _story.RestartAt(_story.Nodes[0].Id);
        };
        foreach (var level in _levels.Levels)
            _selector.AddItem($"{level.Id}   {level.DisplayName}");
        _selector.ItemSelected += index => JumpLevel((int)index);
        _levels.LevelChanged += ShowLevel;
        ShowLevel(_levels.Current.Id);
    }

    private void JumpLevel(int index)
    {
        var entry = _story.Nodes.First(node => node.EntryLevel == _levels.Levels[index].Id);
        _story.RestartAt(entry.Id);
    }

    private void ShowLevel(string id)
    {
        _selector.Select(_levels.CurrentIndex);
        var level = _levels.Current;
        GetNode<Label>("Panel/Stack/Template").Text =
            level.LevelScene.ResourcePath.GetFile() + (level.Emergency ? " · 警报" : "");
        var image = GetNode<TextureRect>("Panel/Stack/InitialImage");
        image.Texture = level.InitialImage;
        image.Visible = image.Texture != null;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _status.Text = _story.Summary;
        var p = _player.GlobalPosition;
        _pose.Text = $"XYZ    {p.X:F2}    {p.Y:F2}    {p.Z:F2} m\nYaw   {_player.RotationDegrees.Y:F1}°    Pitch   {_camera.RotationDegrees.X:F1}°";
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key ||
            key.CtrlPressed || key.AltPressed || key.MetaPressed) return;
        if (key.Keycode == Key.F1)
        {
            Visible = !Visible;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!Visible || _player.Reading) return;
        int count = _levels.Levels.Count;
        int index = _levels.CurrentIndex;
        switch (key.Keycode)
        {
            case Key.Pageup: JumpLevel((index + count - 1) % count); break;
            case Key.Pagedown: JumpLevel((index + 1) % count); break;
            case Key.R: _levels.LoadIndex(index); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }
}
