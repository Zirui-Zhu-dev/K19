using Godot;
using System.Collections.Generic;

/// <summary>
/// 保存本轮游戏的物品、分支选择和门状态。重载关卡时沿用这些记录，避免改写共享的 .tres 资源。
/// </summary>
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
