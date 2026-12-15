using Godot;

/// <summary>
/// 保存可拾取物品的名称和阅读正文，拾取后隐藏模型并禁用交互区域。
/// </summary>
[GlobalClass]
public partial class Pickup : Node3D
{
    [Export] public string ItemName { get; set; } = "";

    [Export(PropertyHint.MultilineText)] public string Body { get; set; } = "";

    public void HideCollected()
    {
        Hide();
        foreach (var child in GetChildren())
            if (child is Interactable area) area.Enabled = false;
    }
}
