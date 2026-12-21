using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Soenneker.Bradix.Suite.Tests;

public sealed class BradixAnnounceRenderTests : BunitContext
{
    [Test]
    public async Task Announcements_share_matching_regions_in_first_seen_order()
    {
        var cut = Render<BradixAnnounceProvider>(p => p.AddChildContent(builder =>
        {
            foreach ((string? region, string text) in new[] { ((string?)null, "default"), ("b", "first"), ("a", "second"), ("b", "third") })
            {
                builder.OpenComponent<BradixAnnounce>(0);
                builder.AddAttribute(1, nameof(BradixAnnounce.RegionIdentifier), region);
                builder.AddAttribute(2, nameof(BradixAnnounce.ChildContent), (RenderFragment)(child => child.AddContent(0, text)));
                builder.CloseComponent();
            }
        }));

        var regions = cut.FindAll("[aria-live=polite]");
        await Assert.That(regions.Count).IsEqualTo(3);
        await Assert.That(regions[0].TextContent).IsEqualTo("default");
        await Assert.That(regions[1].GetAttribute("data-region")).IsEqualTo("b");
        await Assert.That(regions[1].TextContent).IsEqualTo("firstthird");
        await Assert.That(regions[2].TextContent).IsEqualTo("second");
    }
}
