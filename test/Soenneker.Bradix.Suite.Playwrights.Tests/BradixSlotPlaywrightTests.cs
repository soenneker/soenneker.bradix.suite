using System.Threading.Tasks;
using Microsoft.Playwright;
using Soenneker.Playwrights.Session;
using System.Threading;

namespace Soenneker.Bradix.Suite.Playwrights.Tests;

[ClassDataSource<BradixPlaywrightHost>(Shared = SharedType.PerTestSession)]
public sealed class BradixSlotPlaywrightTests : BradixComponentPlaywrightTest
{
    public BradixSlotPlaywrightTests(BradixPlaywrightHost host) : base(host)
    {
    }

[Test]
    public async ValueTask Slot_demo_merges_child_attributes_into_target_element(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.OpenDemoPage(BaseUrl, DemoPageSpecs.Get("/slots"));

        ILocator button = page.Locator("#slot-button");
        await button.PressAsync("Enter");
        await Assertions.Expect(page.Locator("#slot-button + [role=status]")).ToHaveTextAsync("Child clicks: 1. Slot clicks: 1.");

        await Assertions.Expect(button).ToHaveAttributeAsync("title", "child target title");
        await Assertions.Expect(button).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("slot-demo__child"));
        await Assertions.Expect(button).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("primitive__trigger"));
    }
}

