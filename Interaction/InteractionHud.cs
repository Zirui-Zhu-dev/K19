using Godot;

/// <summary>
/// 显示交互提示、限时字幕和文档阅读面板。
/// </summary>
public partial class InteractionHud : CanvasLayer
{
    private Label _prompt;
    private Label _notice;
    private Timer _timer;

    public override void _Ready()
    {
        _prompt = GetNode<Label>("Prompt");
        _notice = GetNode<Label>("Notice");
        _timer = GetNode<Timer>("Timer");
        _timer.Timeout += _notice.Hide;
    }

    public void SetPrompt(string text)
    {
        _prompt.Visible = !string.IsNullOrEmpty(text);
        _prompt.Text = $"[ E ]    {text}";
    }

    public void Notify(string text)
    {
        _notice.Text = text;
        _notice.Visible = !string.IsNullOrEmpty(text);
        _timer.Start();
    }

    public void ShowDocument(string title, string text)
    {
        Clear();
        GetNode<Label>("Reader/Stack/Title").Text = title;
        GetNode<Label>("Reader/Stack/Body").Text = text;
        GetNode<Control>("Reader").Show();
    }

    public void Clear()
    {
        GetNode<Control>("Reader").Hide();
        _timer.Stop();
        _notice.Hide();
        _prompt.Hide();
    }
}
