using Godot;

/// <summary>
/// 描述一个道具在房间中的挂载点，以及相对该挂载点的位置偏移和水平旋转。
/// </summary>
[Tool, GlobalClass]
public partial class LevelSpawn : Resource
{
    [Export] public PackedScene Prefab { get; set; }
    [Export] public string Anchor { get; set; } = "Center";
    [Export] public Vector3 Offset { get; set; }
    [Export] public float YawDegrees { get; set; }
}
