using Godot;
using System.Collections.Generic;

// Per run, never written back into the shared .tres assets.
internal sealed class StoryState
{
    public readonly HashSet<string> Items = new();
    public readonly HashSet<string> Read = new();
    public readonly HashSet<string> Flags = new();
    public readonly HashSet<string> Events = new();
    public readonly HashSet<string> Visited = new();
    public readonly Dictionary<string, string> Choices = new();
    public readonly Dictionary<string, PackedScene> Doors = new();
    public readonly Dictionary<string, bool> Locks = new();
    public readonly HashSet<StoryRule> Fired = new();
}
