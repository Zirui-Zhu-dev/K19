using Godot;

[GlobalClass]
public partial class StoryAction : Resource
{
	public enum Operation
	{
		SetFlag, ClearFlag, Notify, LockDoor, UnlockDoor, ChangeDoor,
		PlaySequence, SendLingBotEvent, StartTimer
	}

	[Export] public Operation Kind { get; set; }
	[Export] public string Key { get; set; } = "";
	[Export] public PackedScene DoorScene { get; set; }
	[Export(PropertyHint.Range, "0,60,0.1,or_greater")] public float Seconds { get; set; }
}
