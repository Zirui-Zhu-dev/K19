using Godot;

/// <summary>将左右手叠在世界画面和 HUD 之间。右手跟随交互，左手由剧情临时抬起。</summary>
public partial class HandOverlay : CanvasLayer
{
    [Export(PropertyHint.Range, "0.2,1,0.01")] public float HeightRatio { get; set; } = 0.74f;

    private AnimatedSprite2D _right;
    private Sprite2D _left;
    private Tween _lift;

    public override void _Ready()
    {
        _right = GetNode<AnimatedSprite2D>("RightHand");
        _left = GetNode<Sprite2D>("LeftHand");
        _right.AnimationFinished += _right.Hide;
        GetViewport().SizeChanged += Layout;
        Layout();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Layout;

    // 贴图保留原始透明边距。以袖口所在的底角为原点，缩放时不拉伸手掌。
    private void Layout()
    {
        var size = GetViewport().GetVisibleRect().Size;
        float side = Mathf.Min(size.Y * HeightRatio, size.X * 0.55f);
        _left.Position = new Vector2(0, size.Y);
        _right.Position = size;
        var frame = _right.SpriteFrames.GetFrameTexture(_right.Animation, 0);
        _right.Offset = -frame.GetSize();
        _right.Scale = Vector2.One * (side / frame.GetHeight());
        if (_left.Texture != null) _left.Scale = Vector2.One * (side / _left.Texture.GetHeight());
    }

    public void PlayRight(Interactable.Gesture gesture, StoryNode.HandOutfit outfit, bool blue)
    {
        if (gesture == Interactable.Gesture.None) return;
        string skin = blue ? $"{outfit}Blue" : outfit.ToString();
        _right.Stop();
        _right.Play($"{skin}_{gesture}");
        _right.Show();
    }

    /// <summary>抬手和收手计入配置的总时长。新动作会取消旧动作的收手回调。</summary>
    public void ShowLeft(Texture2D texture, float seconds)
    {
        _lift?.Kill();
        _left.Texture = texture;
        Layout();
        _left.Offset = Vector2.Zero;
        _left.Show();
        float travel = Mathf.Min(0.18f, seconds / 2);
        _lift = CreateTween().SetTrans(Tween.TransitionType.Quad);
        _lift.TweenProperty(_left, "offset:y", -(float)texture.GetHeight(), travel).SetEase(Tween.EaseType.Out);
        _lift.TweenInterval(seconds - 2 * travel);
        _lift.TweenProperty(_left, "offset:y", 0f, travel).SetEase(Tween.EaseType.In);
        _lift.TweenCallback(Callable.From(_left.Hide));
    }

    public void Clear()
    {
        _lift?.Kill();
        _left.Hide();
        _right.Stop();
        _right.Hide();
    }
}
