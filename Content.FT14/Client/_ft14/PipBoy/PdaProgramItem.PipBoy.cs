namespace Content.Client.PDA;

public sealed partial class PdaProgramItem
{
    private static readonly Color PipBoyNormalColor = Color.FromHex("#1e3522");
    private static readonly Color PipBoyHoverColor = Color.FromHex("#3E6C45");

    private bool _pipBoy;

    /// <summary>Green, text-only program entry as on the fork's Pip-Boy.</summary>
    public void SetPipBoy()
    {
        _pipBoy = true;
        if (Icon.Parent is { } iconBox)
            iconBox.Visible = false;
    }
}
