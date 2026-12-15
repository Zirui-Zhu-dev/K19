using Godot;

/// <summary>
/// 检查本轮游戏中的一项剧情事实。Expected 为 false 时，要求该事实不成立。
/// </summary>
[GlobalClass]
public partial class StoryCondition : Resource
{
    public enum Fact { Flag, Item, Visited, Event, Read }
    [Export] public Fact Kind { get; set; }
    [Export] public string Key { get; set; } = "";
    [Export] public bool Expected { get; set; } = true;

    internal bool Test(StoryState state)
    {
        bool result;

        switch (Kind)
        {
            case Fact.Flag:
                result = state.Flags.Contains(Key);
                break;
            case Fact.Item:
                result = state.Items.Contains(Key);
                break;
            case Fact.Visited:
                result = state.Visited.Contains(Key);
                break;
            case Fact.Event:
                result = state.Events.Contains(Key);
                break;
            case Fact.Read:
                result = state.Read.Contains(Key);
                break;
            default:
                throw new System.ArgumentOutOfRangeException(nameof(Kind));
        }

        return Expected == result;
    }
}
