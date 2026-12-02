using System.Threading.Tasks;
using Microsoft.Playwright;
using Soenneker.Playwrights.Session;
using System.Threading;

namespace Soenneker.Bradix.Suite.Playwrights.Tests;

[ClassDataSource<BradixPlaywrightHost>(Shared = SharedType.PerTestSession)]
public sealed class BradixPortalPlaywrightTests : BradixComponentPlaywrightTest
{
    public BradixPortalPlaywrightTests(BradixPlaywrightHost host) : base(host)
    {
    }

    [Test]
    public async ValueTask Portal_uses_the_page_container_and_honors_an_explicit_override(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.OpenDemoPage(BaseUrl, DemoPageSpecs.Get("/portals"));

        ILocator bodyPortal = page.GetByRole(AriaRole.Region, new() { Name = "Portal example", Exact = true });
        await Assertions.Expect(bodyPortal).ToContainTextAsync("Portaled into body.");
        await Assertions.Expect(page.Locator("body > div > .portal-surface[aria-label='Portal example']")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator("main #component-overlays").GetByRole(AriaRole.Region, new() { Name = "Scoped portal example" }))
                        .ToContainTextAsync("Portaled into the page landmark.");
    }
}
