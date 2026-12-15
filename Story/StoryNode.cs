using Godot;
using Godot.Collections;

[GlobalClass]
public partial class StoryNode : Resource
{
	[Export] public string Id { get; set; } = "";
	[Export] public string Title { get; set; } = "";
	[Export] public string EntryLevel { get; set; } = "";
	[Export] public Array<StoryAction> OnEnter { get; set; } = new();
	[Export] public Array<StoryRule> Reactions { get; set; } = new();
	[Export] public Array<StoryRule> Transitions { get; set; } = new();
	[Export] public bool Ending { get; set; }
}
