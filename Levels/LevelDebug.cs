using Godot;

public partial class LevelDebug : CanvasLayer
{
    private LevelManager _levels;
    private FirstPersonPlayer _player;
    private Camera3D _camera;
    private OptionButton _selector;
    private Label _pose;

    public override void _Ready()
    {
        _levels = GetNode<LevelManager>("../LevelManager");
        _player = GetNode<FirstPersonPlayer>("../Player");
        _camera = _player.GetNode<Camera3D>("Camera3D");
        _pose = GetNode<Label>("Panel/Stack/Pose");
        _selector = GetNode<OptionButton>("Panel/Stack/Selector");
        _selector.ItemSelected += index =>
        {
            if (!_levels.LoadIndex((int)index)) _selector.Select(_levels.CurrentIndex);
        };
        _levels.LevelChanged += ShowLevel;
        ShowLevel(_levels.Current?.Id);
    }

    private void ShowLevel(string id)
    {
        if (_selector.ItemCount != _levels.Levels.Count)
        {
            _selector.Clear();
            foreach (var entry in _levels.Levels)
                _selector.AddItem(entry == null ? "Missing" : $"{entry.Id}   {entry.DisplayName}");
        }
        _selector.Select(_levels.CurrentIndex);
        var level = _levels.Current;
        if (level == null) return;
        GetNode<Label>("Panel/Stack/Template").Text =
            level.LevelScene.ResourcePath.GetFile() + (level.Emergency ? " · 警报" : "");
        var image = GetNode<TextureRect>("Panel/Stack/InitialImage");
        image.Texture = level.InitialImage;
        image.Visible = image.Texture != null;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        var p = _player.GlobalPosition;
        _pose.Text = $"XYZ    {p.X:F2}    {p.Y:F2}    {p.Z:F2} m\nYaw   {_player.RotationDegrees.Y:F1}°    Pitch   {_camera.RotationDegrees.X:F1}°";
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key ||
            key.CtrlPressed || key.AltPressed || key.MetaPressed) return;
        int count = _levels.Levels.Count;
        int index = _levels.CurrentIndex;
        switch (key.Keycode)
        {
            case Key.F1: Visible = !Visible; break;
            case Key.Pageup when count > 0: _levels.LoadIndex((index + count - 1) % count); break;
            case Key.Pagedown when count > 0: _levels.LoadIndex((index + 1) % count); break;
            case Key.R when index >= 0: _levels.LoadIndex(index); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }
}
