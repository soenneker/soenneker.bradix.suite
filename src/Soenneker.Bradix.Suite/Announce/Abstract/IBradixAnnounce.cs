using Microsoft.AspNetCore.Components;

namespace Soenneker.Bradix;

/// <summary>Publishes content to the nearest shared announcement provider.</summary>
public interface IBradixAnnounce
{
    /// <summary>Content to announce. Removed from the live region when this component is disposed.</summary>
    RenderFragment? ChildContent { get; set; }

    /// <summary>The live-region priority: polite (default), assertive, or off.</summary>
    string Type { get; set; }
    /// <summary>Announce the entire region when an entry changes.</summary>
    bool Atomic { get; set; }

    /// <summary>Changes to announce, such as additions or text.</summary>
    string? Relevant { get; set; }

    /// <summary>ARIA role for the announcement region.</summary>
    string? Role { get; set; }

    /// <summary>Groups announcements with matching settings into a distinct region.</summary>
    string? RegionIdentifier { get; set; }
}
