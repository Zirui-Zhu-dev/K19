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

    internal Node3D CreateRoom()
    {
        var room = LevelScene.Instantiate<Node3D>();
        try
        {
            if (Engine.IsEditorHint())
            {
                foreach (var marker in new[] { "Entrance", "Exit" })
                    if (room.GetNodeOrNull<Marker3D>(marker) == null)
                        throw new System.InvalidOperationException($"{Id}: missing marker {marker}");
            }
            var anchors = room.GetNode<Node3D>("SpawnPoints");
            foreach (var spawn in Spawns)
            {
                var anchor = anchors.GetNodeOrNull<Marker3D>(spawn.Anchor)
                    ?? throw new System.InvalidOperationException($"{Id}: unknown spawn point '{spawn.Anchor}'");
                var prop = spawn.Prefab.Instantiate<Node3D>();
                prop.Position = spawn.Offset;
                prop.RotateY(Mathf.DegToRad(spawn.YawDegrees));
                anchor.AddChild(prop, true);
            }
            if (Emergency)
                foreach (var node in room.FindChildren("*", "OmniLight3D", true, false))
                    if (node.IsInGroup("cabin_lights")) ((OmniLight3D)node).LightColor = new Color("ff5035");
            return room;
        }
        catch
        {
            room.Free();
            throw;
        }
    }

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
