using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Soenneker.Bradix.Suite.Tests;

public sealed class CompositionBatchTests : BunitContext
{
    [Test]
    public async Task Slot_targets_only_the_supplied_element()
    {
        var cut = Render<BradixSlot>(p => p.Add(c => c.ElementName, "button")
            .Add(c => c.Class, "action")
            .Add(c => c.Slottable, (RenderFragment target) => builder =>
            {
                builder.AddMarkupContent(0, "<span>Before</span>");
                builder.AddContent(1, target);
                builder.AddMarkupContent(2, "<span>After</span>");
            }).AddChildContent("Save"));
        await Assert.That(cut.Find("span + button.action").TextContent).IsEqualTo("Save");
        await Assert.That(cut.FindAll("span.action")).IsEmpty();
    }

    [Test]
    public async Task Announcements_can_use_separate_live_regions()
    {
        var cut = Render<BradixAnnounceProvider>(p => p.AddChildContent<BradixAnnounce>(a => a
            .Add(c => c.Role, "log").Add(c => c.Atomic, true).Add(c => c.Relevant, "text")
            .Add(c => c.RegionIdentifier, "activity").AddChildContent("Saved")));
        await Assert.That(cut.Find("[role=log][aria-atomic=true][aria-relevant=text][data-region=activity]").TextContent.Trim()).IsEqualTo("Saved");
    }
}
