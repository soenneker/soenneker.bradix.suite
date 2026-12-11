using System.Collections.Generic;

namespace Soenneker.Bradix.Suite.Tests;

public sealed partial class BradixAttributeProbe : BradixIdentifiableElement
{
    public void Configure(string? id = null, string? cssClass = null, string? style = null,
        IReadOnlyDictionary<string, object>? additionalAttributes = null)
    {
        Id = id;
        Class = cssClass;
        Style = style;
        AdditionalAttributes = additionalAttributes;
    }

    public Dictionary<string, object> Forward() => BuildAdditionalAttributes();

    public Dictionary<string, object> BuildOptional(string? value) => BuildAttributes(
        ("role", value), ("a", null), ("b", null), ("c", null), ("d", null),
        ("e", null), ("f", null), ("g", null), ("h", null));

    public Dictionary<string, object> BuildEmpty() => BuildAttributes();

    public Dictionary<string, object> BuildPopulated() => BuildAttributes(
        ("role", "button"), ("data-state", "open"), ("data-a", "a"), ("data-b", "b"),
        ("data-c", "c"), ("data-d", "d"), ("data-e", "e"), ("data-f", "f"));
}
