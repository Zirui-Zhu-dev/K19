using Godot;
using Godot.Collections;

[Tool, GlobalClass]
public partial class LevelDefinition : Resource
{
    [Export] public string Id { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";
    [Export] public string NextLevelId { get; set; } = "";
    [Export] public PackedScene LevelScene { get; set; }
    [Export] public Array<LevelSpawn> Spawns { get; set; } = new();

    [Export] public bool Emergency { get; set; }

    [ExportGroup("LingBot")]
    [Export] public Texture2D InitialImage { get; set; }
    [Export] public Array<Texture2D> ReferenceImages { get; set; } = new();

    // Nested resource edits and array edits don't always emit Resource.Changed.
    internal int GeometryKey()
    {
        var hash = new System.HashCode();
        hash.Add(Id);
        hash.Add(LevelScene);
        hash.Add(Emergency);
        foreach (var spawn in Spawns)
        {
            hash.Add(spawn?.Prefab);
            hash.Add(spawn?.Anchor);
            hash.Add(spawn?.Offset);
            hash.Add(spawn?.YawDegrees);
        }
        return hash.ToHashCode();
    }
}
