using System;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Soenneker.Playwrights.Extensions.TestPages;
using Soenneker.Playwrights.Session;
using Soenneker.Playwrights.Tests.Unit;
using System.Threading;

namespace Soenneker.Bradix.Suite.Playwrights.Tests;

[ClassDataSource<BradixPlaywrightHost>(Shared = SharedType.PerTestSession)]
public sealed class BradixSelectPlaywrightTests : BradixComponentPlaywrightTest
{
    public BradixSelectPlaywrightTests(BradixPlaywrightHost host) : base(host)
    {
    }

    [Test]
    public async ValueTask Select_preserves_keystrokes_from_a_control_inside_an_option(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;
        await page.OpenDemoPage(BaseUrl, DemoPageSpecs.Get("/selects"));
        ILocator trigger = page.Locator("[role='combobox'][aria-label='Fruit or vegetable']");
        string original = await trigger.InnerTextAsync();
        await trigger.ClickAsync();
        ILocator banana = page.GetByRole(AriaRole.Option, new() { Name = "Banana", Exact = true }).First;
        await banana.EvaluateAsync("""
            option => {
                const input = document.createElement('input');
                input.setAttribute('aria-label', 'Option note');
                option.append(input);
                input.focus();
            }
            """);
        ILocator input = page.GetByRole(AriaRole.Textbox, new() { Name = "Option note" });
        await input.PressSequentiallyAsync("a b");
        await input.PressAsync("Home");
        await input.PressAsync("ArrowRight");
        await input.PressAsync("Enter");
        await Assertions.Expect(input).ToBeFocusedAsync();
        await Assertions.Expect(input).ToHaveValueAsync("a b");
        await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await Assertions.Expect(trigger).ToHaveTextAsync(original);
        await banana.FocusAsync();
        await banana.PressAsync("Enter");
        await Assertions.Expect(trigger).ToContainTextAsync("Banana");
    }

    [Test]
    public async ValueTask Select_escape_cancels_and_space_commits_the_focused_option(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;
        await page.OpenDemoPage(BaseUrl, DemoPageSpecs.Get("/selects"));
        ILocator trigger = page.GetByRole(AriaRole.Combobox, new() { Name = "Fruit or vegetable" });
        string original = await trigger.InnerTextAsync();

        await trigger.ClickAsync();
        ILocator option = page.GetByRole(AriaRole.Option, new() { Name = "Banana", Exact = true }).First;
        await option.FocusAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await Assertions.Expect(trigger).ToBeFocusedAsync();
        await Assertions.Expect(trigger).ToHaveTextAsync(original);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeVisibleAsync();

        await trigger.ClickAsync();
        await option.FocusAsync();
        await page.Keyboard.PressAsync("Space");
        await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await Assertions.Expect(trigger).ToContainTextAsync("Banana");
        await Assertions.Expect(trigger).ToBeFocusedAsync();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async ValueTask Select_typeahead_tab_commits_and_moves_focus(bool backward, CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;
        await page.GotoAndWaitForReady($"{BaseUrl}selects", static p => p.Locator("[role='combobox']").First,
            expectedTitle: "Blazor Select: Groups & Form Validation | Bradix");
        ILocator trigger = page.Locator("[role='combobox']").First;
        await trigger.EvaluateAsync("element => { for (const side of ['before', 'after']) { const input = document.createElement('input'); input.id = 'tab-' + side; element[side](input); } }");
        await trigger.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Option, new() { Name = "Apple", Exact = true })).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("ban");
        await Assertions.Expect(page.GetByRole(AriaRole.Option, new() { Name = "Banana", Exact = true })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync(backward ? "Shift+Tab" : "Tab");
        await Assertions.Expect(trigger).ToContainTextAsync("Banana");
        await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await Assertions.Expect(page.Locator(backward ? "#tab-before" : "#tab-after")).ToBeFocusedAsync();
    }

    [Test]
    public async ValueTask Select_demo_opens_options_and_updates_current_selection(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.GotoAndWaitForReady($"{BaseUrl}selects", static p => p.Locator("[role='combobox']")
                                                                        .First, expectedTitle: "Blazor Select: Groups & Form Validation | Bradix");

        ILocator trigger = page.Locator("[role='combobox']")
                               .First;

        await Assertions.Expect(trigger)
                        .ToContainTextAsync("Select a fruit");

        await trigger.ClickAsync();

        ILocator listBox = page.Locator("[role='listbox']:visible")
                               .First;
        await Assertions.Expect(listBox)
                        .ToBeVisibleAsync();
        ILocator options = listBox.Locator("[role='option']");
        await Assertions.Expect(options.Nth(0))
                        .ToContainTextAsync("Apple");
        await Assertions.Expect(options.Nth(1))
                        .ToContainTextAsync("Banana");
        await Assertions.Expect(options.Nth(2))
                        .ToContainTextAsync("Blueberry");
        await Assertions.Expect(options.Nth(3))
                        .ToContainTextAsync("Grapes");

        ILocator bananaOption = options.Nth(1);
        await bananaOption.ClickAsync();

        await Assertions.Expect(trigger)
                        .ToContainTextAsync("Banana");
        await Assertions.Expect(listBox)
                        .Not.ToBeVisibleAsync();
        await Assertions.Expect(trigger)
                        .ToBeFocusedAsync();
    }

    [Test]
    public async ValueTask Select_demo_portals_content_and_closes_on_outside_click(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.GotoAndWaitForReady($"{BaseUrl}selects", static p => p.Locator("[role='combobox']")
                                                                        .First, expectedTitle: "Blazor Select: Groups & Form Validation | Bradix");

        ILocator trigger = page.Locator("[role='combobox']")
                               .First;

        await trigger.ClickAsync();

        await Assertions.Expect(trigger)
                        .ToHaveAttributeAsync("aria-expanded", "true");
        await Assertions.Expect(trigger)
                        .ToHaveAttributeAsync("data-state", "open");

        ILocator listBox = page.Locator("[role='listbox']:visible")
                               .First;
        await Assertions.Expect(listBox)
                        .ToBeVisibleAsync();
        await Assertions.Expect(listBox)
                        .ToHaveAttributeAsync("data-state", "open");

        await Assertions.Expect(page.Locator("main #component-overlays [role='listbox'][data-state='open']"))
                        .ToHaveCountAsync(1);

        await ClickJustOutside(page, listBox);

        await Assertions.Expect(trigger)
                        .ToHaveAttributeAsync("aria-expanded", "false");
        await Assertions.Expect(listBox)
                        .Not.ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-bradix-dismissable-layer-ready]")).ToHaveCountAsync(0);

        await trigger.ClickAsync();
        await Assertions.Expect(listBox).ToBeVisibleAsync();
    }

    [Test]
    public async ValueTask Select_demo_marks_disabled_items_and_checked_selection_correctly(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.GotoAndWaitForReady($"{BaseUrl}selects", static p => p.Locator("[role='combobox']")
                                                                        .First, expectedTitle: "Blazor Select: Groups & Form Validation | Bradix");

        ILocator trigger = page.Locator("[role='combobox']")
                               .First;

        await trigger.ClickAsync();

        ILocator carrotOption = page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = "Carrot", Exact = true });
        await Assertions.Expect(carrotOption)
                        .ToHaveAttributeAsync("aria-disabled", "true");
        await Assertions.Expect(carrotOption)
                        .ToHaveAttributeAsync("data-disabled", "");
        await Assertions.Expect(carrotOption)
                        .ToHaveAttributeAsync("data-state", "unchecked");

        ILocator bananaOption = page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = "Banana", Exact = true });
        await bananaOption.ClickAsync();

        await trigger.ClickAsync();

        ILocator selectedBanana = page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = "Banana", Exact = true });
        await Assertions.Expect(selectedBanana)
                        .ToHaveAttributeAsync("data-state", "checked");
        await Assertions.Expect(selectedBanana)
                        .ToHaveAttributeAsync("aria-selected", "true");
    }

    [Test]
    public async ValueTask Select_demo_home_and_end_keys_move_focus_to_first_and_last_enabled_options(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}selects",
            static p => p.Locator("[role='combobox']").First,
            expectedTitle: "Blazor Select: Groups & Form Validation | Bradix");

        ILocator trigger = page.Locator("[role='combobox']").First;
        await trigger.ClickAsync();

        ILocator listbox = page.Locator("[role='listbox']:visible").First;
        ILocator apple = page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = "Apple", Exact = true });
        ILocator pork = page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = "Pork", Exact = true });

        await Assertions.Expect(apple).ToBeFocusedAsync();

        await listbox.FocusAsync();
        await page.Keyboard.PressAsync("End");

        await Assertions.Expect(pork).ToBeFocusedAsync();

        await listbox.FocusAsync();
        await page.Keyboard.PressAsync("Home");

        await Assertions.Expect(apple).ToBeFocusedAsync();
    }

    [Test]
    public async ValueTask Select_demo_typeahead_moves_focus_to_matching_enabled_option(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}selects",
            static p => p.Locator("[role='combobox']").First,
            expectedTitle: "Blazor Select: Groups & Form Validation | Bradix");

        ILocator trigger = page.Locator("[role='combobox']").First;
        await trigger.ClickAsync();

        string? contentId = await trigger.GetAttributeAsync("aria-controls");
        await Assert.That(string.IsNullOrWhiteSpace(contentId)).IsFalse();

        ILocator listbox = page.Locator($"#{contentId}");
        ILocator highlightedGrapes = listbox.Locator("[role='option'][data-highlighted]").Filter(new LocatorFilterOptions { HasText = "Grapes" });

        await listbox.FocusAsync();
        await page.Keyboard.PressAsync("g");

        await Assertions.Expect(highlightedGrapes).ToHaveCountAsync(1);
    }

    [Test]
    public async ValueTask Select_demo_repeated_typeahead_cycles_matching_options(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}selects",
            static p => p.Locator("[role='combobox']").First,
            expectedTitle: "Blazor Select: Groups & Form Validation | Bradix");

        ILocator trigger = page.Locator("[role='combobox']").First;
        await trigger.ClickAsync();

        ILocator listbox = page.Locator("[role='listbox']:visible").First;
        ILocator banana = page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = "Banana", Exact = true });
        ILocator blueberry = page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = "Blueberry", Exact = true });

        await listbox.FocusAsync();
        await page.Keyboard.PressAsync("b");
        await Assertions.Expect(banana).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("b");
        await Assertions.Expect(blueberry).ToBeFocusedAsync();
    }

    [Test]
    public async ValueTask Select_demo_typeahead_skips_disabled_matching_option(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}selects",
            static p => p.Locator("[role='combobox']").First,
            expectedTitle: "Blazor Select: Groups & Form Validation | Bradix");

        ILocator trigger = page.Locator("[role='combobox']").First;
        await trigger.ClickAsync();

        string? contentId = await trigger.GetAttributeAsync("aria-controls");
        await Assert.That(string.IsNullOrWhiteSpace(contentId)).IsFalse();

        ILocator listbox = page.Locator($"#{contentId}");
        ILocator carrot = listbox.Locator("[role='option']:visible").Filter(new LocatorFilterOptions { HasText = "Carrot" }).First;

        await Assertions.Expect(carrot).ToHaveAttributeAsync("aria-disabled", "true");

        await page.Keyboard.PressAsync("c");

        await Assertions.Expect(listbox).ToBeVisibleAsync();
        await Assertions.Expect(carrot).Not.ToHaveAttributeAsync("data-highlighted", string.Empty);
    }

    [Test]
    public async ValueTask Select_demo_item_aligned_content_keeps_selected_item_visible_within_viewport(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;
        await page.SetViewportSizeAsync(360, 420);

        await page.GotoAndWaitForReady(
            $"{BaseUrl}selects",
            static p => p.Locator("[role='combobox']").First,
            expectedTitle: "Blazor Select: Groups & Form Validation | Bradix");

        ILocator trigger = page.Locator("[role='combobox']").First;
        await trigger.ClickAsync();

        ILocator pork = page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = "Pork", Exact = true });
        await pork.ClickAsync();

        await Assertions.Expect(trigger).ToContainTextAsync("Pork");
        await Assertions.Expect(trigger).ToBeFocusedAsync();

        await trigger.ClickAsync();

        ILocator listBox = page.Locator("[role='listbox'][data-position='item-aligned']:visible").First;
        await Assertions.Expect(listBox).ToBeVisibleAsync();

        ILocator selectedPork = listBox.GetByRole(AriaRole.Option, new LocatorGetByRoleOptions { Name = "Pork", Exact = true });
        await Assertions.Expect(selectedPork).ToHaveAttributeAsync("data-state", "checked");
        await Assertions.Expect(selectedPork).ToBeVisibleAsync();

        var contentPositionedWithinViewport = await page.EvaluateAsync<bool>(
            """
            () => {
              const listbox = document.querySelector('[role="listbox"][data-position="item-aligned"][data-state="open"]');
              const wrapper = document.querySelector('[data-radix-select-position="item-aligned"]');
              const selected = listbox?.querySelector('[role="option"][data-state="checked"]');
              if (!listbox || !wrapper || !selected) {
                return false;
              }

              const listboxRect = listbox.getBoundingClientRect();
              const wrapperRect = wrapper.getBoundingClientRect();
              const selectedRect = selected.getBoundingClientRect();
              const margin = 10;

              return wrapperRect.top >= 0 &&
                wrapperRect.bottom <= window.innerHeight &&
                listboxRect.left >= margin &&
                listboxRect.right <= window.innerWidth - margin &&
                selectedRect.top >= listboxRect.top &&
                selectedRect.bottom <= listboxRect.bottom &&
                window.getComputedStyle(wrapper).position === 'fixed';
            }
            """);

        await Assert.That(contentPositionedWithinViewport).IsTrue();
    }

    [Test]
    public async ValueTask Select_demo_mouse_wheel_overscroll_stays_at_bottom(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;
        await page.SetViewportSizeAsync(420, 420);

        await page.GotoAndWaitForReady(
            $"{BaseUrl}selects?testScenarios=true",
            static p => p.GetByRole(AriaRole.Combobox, new PageGetByRoleOptions { Name = "Open scroll boundary select", Exact = true }),
            expectedTitle: "Blazor Select: Groups & Form Validation | Bradix");

        ILocator trigger = page.GetByRole(AriaRole.Combobox, new PageGetByRoleOptions { Name = "Open scroll boundary select", Exact = true });
        await trigger.ClickAsync();

        ILocator listBox = page.Locator("[role='listbox'][data-position='item-aligned']:visible").First;
        ILocator viewport = listBox.Locator("[data-radix-select-viewport]");
        await Assertions.Expect(listBox).ToBeVisibleAsync();

        LocatorBoundingBoxResult? viewportBox = await viewport.BoundingBoxAsync();
        await Assert.That(viewportBox).IsNotNull();
        await page.Mouse.MoveAsync(viewportBox!.X + viewportBox.Width / 2, viewportBox.Y + viewportBox.Height / 2);

        double[] metrics = await ReadViewportScrollMetrics(viewport);
        for (var i = 0; i < 24 && !IsAtScrollBottom(metrics); i++)
        {
            await page.Mouse.WheelAsync(0, 700);
            await Task.Delay(25, cancellationToken: cancellationToken);
            metrics = await ReadViewportScrollMetrics(viewport);
        }

        double maxScrollTop = GetMaxScrollTop(metrics);
        await Assert.That(maxScrollTop).IsGreaterThan(0);
        await Assert.That(IsAtScrollBottom(metrics)).IsTrue();

        for (var i = 0; i < 6; i++)
        {
            await page.Mouse.WheelAsync(0, 700);
            await Task.Delay(25, cancellationToken: cancellationToken);
        }

        double[] afterOverscrollMetrics = await ReadViewportScrollMetrics(viewport);
        await Assert.That(afterOverscrollMetrics[0]).IsGreaterThan(0);
        await Assert.That(IsAtScrollBottom(afterOverscrollMetrics)).IsTrue();
    }

    [Test]
    public async ValueTask Select_demo_supports_nested_select_inside_modal_dialog(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.GotoAndWaitForReady($"{BaseUrl}selects?testScenarios=true", static p => p.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Open select dialog", Exact = true }),
            expectedTitle: "Blazor Select: Groups & Form Validation | Bradix");

        ILocator dialogTrigger = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Open select dialog", Exact = true });
        await dialogTrigger.ClickAsync();

        ILocator dialog = page.GetByRole(AriaRole.Dialog, new PageGetByRoleOptions { Name = "Select dialog", Exact = true, IncludeHidden = true });
        await Assertions.Expect(dialog).ToBeVisibleAsync();

        ILocator trigger = dialog.GetByRole(AriaRole.Combobox, new LocatorGetByRoleOptions { Name = "Open nested select", Exact = true, IncludeHidden = true });
        await trigger.ClickAsync();

        ILocator listBox = page.GetByRole(AriaRole.Listbox);
        await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await Assertions.Expect(listBox).ToBeVisibleAsync();

        ILocator remix = listBox.GetByRole(AriaRole.Option, new LocatorGetByRoleOptions { Name = "Remix", Exact = true });
        await remix.FocusAsync();
        await Assertions.Expect(remix).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await Assertions.Expect(trigger).ToContainTextAsync("Remix");
        await Assertions.Expect(trigger).ToBeFocusedAsync();

        await trigger.ClickAsync();
        await Assertions.Expect(listBox).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(listBox).ToBeHiddenAsync();
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await Assertions.Expect(trigger).ToBeFocusedAsync();
    }

    [Test]
    public async ValueTask Select_demo_native_form_requires_selection_and_submits_selected_value(CancellationToken cancellationToken)
    {
        await using BrowserSession session = await CreateSession(cancellationToken: cancellationToken);
        IPage page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}selects?testScenarios=true",
            static p => p.GetByTestId("select-native-form-result"),
            expectedTitle: "Blazor Select: Groups & Form Validation | Bradix");

        ILocator form = page.GetByTestId("select-native-form");
        ILocator result = page.GetByTestId("select-native-form-result");
        ILocator hiddenSelect = page.Locator("select[name='framework']");

        await Assertions.Expect(result).ToContainTextAsync("No submission yet.");
        await Assertions.Expect(hiddenSelect).ToHaveAttributeAsync("required", string.Empty);
        var isInitiallyValid = await hiddenSelect.EvaluateAsync<bool>("element => element.checkValidity()");
        await Assert.That(isInitiallyValid).IsFalse();
        ILocator trigger = form.GetByRole(AriaRole.Combobox, new LocatorGetByRoleOptions { Name = "Select framework", Exact = true });
        await trigger.ClickAsync();
        ILocator listBox = page.Locator("[role='listbox']:visible").First;
        await Assertions.Expect(listBox).ToBeVisibleAsync();
        ILocator astroOption = listBox.GetByRole(AriaRole.Option, new LocatorGetByRoleOptions { Name = "Astro", Exact = true });
        await astroOption.FocusAsync();
        await Assertions.Expect(astroOption).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Assertions.Expect(trigger).ToContainTextAsync("Astro");
        await Assertions.Expect(hiddenSelect).ToHaveValueAsync("astro");
        var isValidAfterSelection = await hiddenSelect.EvaluateAsync<bool>("element => element.checkValidity()");
        await Assert.That(isValidAfterSelection).IsTrue();

        await form.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Submit native form", Exact = true }).ClickAsync();
        await Assertions.Expect(result).ToContainTextAsync("framework=astro");
    }

    private static async Task ClickJustOutside(IPage page, ILocator locator)
    {
        LocatorBoundingBoxResult? box = await locator.BoundingBoxAsync();
        await Assert.That(box).IsNotNull();
        float x = box!.X > 40 ? box.X - 20 : box.X + box.Width + 20;
        float y = box.Y > 40 ? box.Y - 20 : box.Y + 20;
        await page.Mouse.ClickAsync(x, y);
    }

    private static Task<double[]> ReadViewportScrollMetrics(ILocator viewport)
    {
        return viewport.EvaluateAsync<double[]>("element => [element.scrollTop, element.scrollHeight, element.clientHeight]");
    }

    private static bool IsAtScrollBottom(double[] metrics)
    {
        return Math.Ceiling(metrics[0]) >= GetMaxScrollTop(metrics) - 1;
    }

    private static double GetMaxScrollTop(double[] metrics)
    {
        return Math.Max(metrics[1] - metrics[2], 0);
    }
}

