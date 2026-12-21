using Godot;

/// <summary>
/// 显示交互提示、限时字幕和文档阅读面板。
/// </summary>
public partial class InteractionHud : CanvasLayer
{
	private Label _prompt;
	private Label _notice;
	private Timer _timer;
	private Tween _fade;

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

	/// <summary>剧情短句和结局共用字幕卡。黑白转场覆盖全屏，场景结局保留上方视野。</summary>
	public void ShowCard(StoryNode node)
	{
		var card = GetNode<ColorRect>("Card");
		_fade?.Kill();
		card.Visible = node.Ending || node.CardText.Length > 0;
		if (!card.Visible) return;
		Clear();
		bool fromWhite = card.Color == Colors.White;
		bool white = node.Background == StoryNode.Backdrop.White;
		card.Color = node.Background switch
		{
			StoryNode.Backdrop.Black => Colors.Black,
			StoryNode.Backdrop.White => Colors.White,
			_ => new Color(0, 0, 0, 0.18f)
		};
		var caption = card.GetNode<Label>("Caption");
		// 原始资源同时含有转义换行与多行字符串，统一行距，避免挤占重开提示。
        caption.Text = node.CardText.Replace("\r", "").Replace("\n\n", "\n");
		caption.Modulate = white ? Colors.Black : Colors.White;
		card.GetNode<ColorRect>("Shade").Visible = node.Background == StoryNode.Backdrop.Scene;
		var title = card.GetNode<Label>("Title");
		title.Visible = node.Ending;
		title.Text = node.Title;
		card.GetNode<Label>("Restart").Visible = node.Ending;

		// 先让玩家看清结局空间，再淡入文字。白屏分支直接从白色过渡到黑色。
		card.Modulate = Colors.White;
		if (!node.Ending) return;
		_fade = CreateTween();
		if (fromWhite && node.Background == StoryNode.Backdrop.Black)
			_fade.TweenProperty(card, "color", Colors.Black, 1.1).From(Colors.White);
		else
		{
			card.Modulate = Colors.Transparent;
			_fade.TweenProperty(card, "modulate", Colors.White, 1.2).SetDelay(1.5);
		}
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
