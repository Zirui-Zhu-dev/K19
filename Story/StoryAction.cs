using Godot;

/// <summary>
/// 配置一条剧情动作。Key 的含义随动作类型变化，例如字幕用正文，换门用出口所在的关卡 ID。
/// </summary>
[GlobalClass]
public partial class StoryAction : Resource
{
	public enum Operation
	{
		SetFlag, ClearFlag, Notify, LockDoor, UnlockDoor, ChangeDoor,
		PlaySequence, SendLingBotEvent, StartTimer, ShowLeftHand
	}

	[Export] public Operation Kind { get; set; }
	[Export] public string Key { get; set; } = "";
	[Export] public PackedScene DoorScene { get; set; }
	[Export] public Texture2D HandTexture { get; set; }
	[Export(PropertyHint.Range, "0,60,0.1,or_greater")] public float Seconds { get; set; }
}
