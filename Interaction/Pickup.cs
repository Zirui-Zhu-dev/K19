using Godot;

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
