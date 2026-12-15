using Godot;

[GlobalClass]
public partial class StoryCondition : Resource
{
    public enum Fact { Flag, Item, Visited, Event, Read }
    [Export] public Fact Kind { get; set; }
    [Export] public string Key { get; set; } = "";
    [Export] public bool Expected { get; set; } = true;

    internal bool Test(StoryState state) => Expected == (Kind switch
    {
        Fact.Flag => state.Flags.Contains(Key),
        Fact.Item => state.Items.Contains(Key),
        Fact.Visited => state.Visited.Contains(Key),
        Fact.Event => state.Events.Contains(Key),
        Fact.Read => state.Read.Contains(Key),
        _ => throw new System.ArgumentOutOfRangeException(nameof(Kind))
    });
}
