using Godot;

[Tool, GlobalClass]
public partial class LevelSpawn : Resource
{
    [Export] public PackedScene Prefab { get; set; }
    [Export] public string Anchor { get; set; } = "Center";
    [Export] public Vector3 Offset { get; set; }
    [Export] public float YawDegrees { get; set; }
}
