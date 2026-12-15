using Godot;
using Godot.Collections;
using System.Linq;

public enum StoryEvent { Interacted, ItemCollected, ItemRead, AreaEntered, DoorCrossed, SequenceCompleted, TimerElapsed }

/// <summary>
/// 定义事件触发条件和对应动作。用作分支时，NextNode 指定跳转目标。
/// </summary>
[GlobalClass]
public partial class StoryRule : Resource
{
    public enum MatchMode { All, Any }
    [Export] public StoryEvent Trigger { get; set; }
    [Export] public string[] Sources { get; set; } = System.Array.Empty<string>();
    [Export] public MatchMode Match { get; set; }
    [Export] public Array<StoryCondition> Conditions { get; set; } = new();
    [Export] public bool Once { get; set; } = true;
    [Export] public Array<StoryAction> Actions { get; set; } = new();
    [Export] public string NextNode { get; set; } = "";

    /// <summary>Sources 中任一来源命中即可，留空接受所有来源。All 和 Any 只作用于 Conditions。</summary>
    internal bool Matches(StoryState state, StoryEvent kind, string source)
    {
        if (Trigger != kind || (Sources.Length > 0 && !Sources.Contains(source))) return false;
        return Conditions.Count == 0 || (Match == MatchMode.All
            ? Conditions.All(c => c.Test(state))
            : Conditions.Any(c => c.Test(state)));
    }
}
