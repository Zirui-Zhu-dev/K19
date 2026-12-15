using Godot;
using Godot.Collections;

/// <summary>配置一个剧情节点的入口空间、进场动作、事件响应和分支。多个节点可以共用同一空间。</summary>
[GlobalClass]
public partial class StoryNode : Resource
{
	public enum HandOutfit { Army, Hospital }
	public enum Backdrop { Scene, Black, White }

	[Export] public string Id { get; set; } = "";
	[Export] public string Title { get; set; } = "";
	[Export] public string EntryLevel { get; set; } = "";
	[Export] public HandOutfit Outfit { get; set; }
	[Export] public string ReturnVia { get; set; } = "";
	[Export] public bool KeepPose { get; set; }
	[Export] public Array<StoryAction> OnEnter { get; set; } = new();
	[Export] public Array<StoryRule> Reactions { get; set; } = new();
	[Export] public Array<StoryRule> Transitions { get; set; } = new();
	[Export] public Backdrop Background { get; set; }
	[Export(PropertyHint.MultilineText)] public string CardText { get; set; } = "";
	[Export] public bool Ending { get; set; }
}
