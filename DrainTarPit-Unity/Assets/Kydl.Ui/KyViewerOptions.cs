// KyViewerOptions.cs - What a mod tells the shared 3D viewer (KyViewer): its texts, its settings and how the model
// stands

namespace KydlCore.Ui;

/// <summary>What a mod tells <see cref="KyViewer" />: its texts, its settings and how the model stands.</summary>
public sealed class KyViewerOptions
{
    /// <summary>The help line in the lower corner, in the player's language.</summary>
    public string Hint { get; set; } = "";

    /// <summary>The text of the button that returns to the default view (null = "Reset").</summary>
    public string ResetText { get; set; }

    /// <summary>The note shown when there is no 3D view.</summary>
    public string Unavailable { get; set; } = "";

    /// <summary>Speeds, limits, lights and the height of the view (null = the defaults).</summary>
    public KyViewerSettings Settings { get; set; }

    /// <summary>0, 1, ...: another number for each viewer of a mod that can be open at the same time.</summary>
    public int Slot { get; set; }

    /// <summary>
    ///     True for a standing figure: it stays upright and faces the player. False lays the longest side across the
    ///     view (items).
    /// </summary>
    public bool Upright { get; set; }
}
