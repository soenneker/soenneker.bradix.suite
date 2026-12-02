using System.Threading.Tasks;
using Microsoft.Playwright;
using Soenneker.Playwrights.Session;
using System.Threading;

namespace Soenneker.Bradix.Suite.Playwrights.Tests;

[ClassDataSource<BradixPlaywrightHost>(Shared = SharedType.PerTestSession)]
public sealed class BradixTooltipPlaywrightTests : BradixComponentPlaywrightTest
{
    public BradixTooltipPlaywrightTests(BradixPlaywrightHost host) : base(host)
    {
    }

[Test]
    public async ValueTask Tooltip_demo_supports_nested_tooltip_inside_modal_dialog(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.OpenDemoPage(BaseUrl, DemoPageSpecs.Get("/tooltips"));

        ILocator dialogTrigger = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Open tooltip dialog", Exact = true });
        await dialogTrigger.ClickAsync();

        ILocator dialog = page.GetByRole(AriaRole.Dialog, new PageGetByRoleOptions { Name = "Tooltip dialog", Exact = true });
        await Assertions.Expect(dialog).ToBeVisibleAsync();

        ILocator tooltipTrigger = dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Show nested tooltip", Exact = true });
        await tooltipTrigger.HoverAsync();

        ILocator tooltip = page.GetByRole(AriaRole.Tooltip, new PageGetByRoleOptions { Name = "Nested tooltip", Exact = true });
        await Assertions.Expect(tooltip).ToBeVisibleAsync();
        ILocator content = page.Locator(".tooltip-demo__content:visible").Last;
        bool retainedFocus = await content.EvaluateAsync<bool>("""
            element => {
                element.tabIndex = -1;
                element.focus();
                return document.activeElement === element && !element.closest('[role="dialog"]');
            }
            """);
        await Assert.That(retainedFocus).IsTrue();
        bool containedFocus = await page.EvaluateAsync<bool>("""
            () => {
                const outside = document.createElement('button');
                document.body.append(outside);
                try {
                    outside.focus();
                    return document.activeElement !== outside &&
                        !!document.activeElement?.closest('[data-bradix-focus-scope], [data-bradix-focus-owners]');
                } finally {
                    outside.remove();
                }
            }
            """);
        await Assert.That(containedFocus).IsTrue();
        await Assertions.Expect(dialog).ToBeVisibleAsync();
    }

[Test]
    public async ValueTask Tooltip_demo_hides_content_after_pointer_leaves_trigger_and_content(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.OpenDemoPage(BaseUrl, DemoPageSpecs.Get("/tooltips"));

        ILocator trigger = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "+", Exact = true });
        ILocator tooltip = page.GetByRole(AriaRole.Tooltip, new PageGetByRoleOptions { Name = "Add to library", Exact = true });

        await trigger.HoverAsync();
        await Assertions.Expect(tooltip).ToBeVisibleAsync();

        await page.Locator("body").HoverAsync(new LocatorHoverOptions
        {
            Position = new Position
            {
                X = 5,
                Y = 5
            }
        });

        await Assertions.Expect(tooltip).Not.ToBeVisibleAsync();
    }

[Test]
    public async ValueTask Tooltip_demo_reveals_content_on_hover(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.OpenDemoPage(BaseUrl, DemoPageSpecs.Get("/tooltips"));

        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "+", Exact = true }).HoverAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Tooltip, new PageGetByRoleOptions { Name = "Add to library", Exact = true })).ToBeVisibleAsync();
    }
}

