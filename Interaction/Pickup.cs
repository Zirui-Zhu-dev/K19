using Godot;

[GlobalClass]
public partial class Pickup : Node3D
{
    [Export] public string ItemName { get; set; } = "";

    public void HideCollected()
    {
        Hide();
        foreach (var child in GetChildren())
            if (child is Interactable area) area.Enabled = false;
    }
}
