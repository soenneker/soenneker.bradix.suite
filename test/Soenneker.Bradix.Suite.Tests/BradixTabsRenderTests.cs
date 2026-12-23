using System.Linq;
using System;
using System.Text.Json;
using System.Collections.Generic;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit.Rendering;
using System.Threading;

namespace Soenneker.Bradix.Suite.Tests;

public sealed class BradixTabsRenderTests : BunitContext
{
    public BradixTabsRenderTests()
    {
        BunitJSModuleInterop module = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix.js");
        module.SetupVoid("registerRovingFocusNavigationKeys", _ => true).SetVoidResult();
        module.SetupVoid("unregisterRovingFocusNavigationKeys", _ => true).SetVoidResult();
        module.SetupVoid("registerPresence", _ => true).SetVoidResult();
        module.SetupVoid("unregisterPresence", _ => true).SetVoidResult();
        module.SetupVoid("waitForPresenceCallbacks", _ => true).SetVoidResult();
        module.Setup<JsonElement?>("getPresenceState", _ => true)
            .SetResult(JsonSerializer.SerializeToElement(new BradixPresenceSnapshot { AnimationName = "none", Display = "block" }, BradixInteropJsonContext.Default.BradixPresenceSnapshot));
        Services.AddBradixTestInterops();
    }

    [Test]
    public async Task Arbitrary_values_produce_unique_stable_linked_ids()
    {
        var values = new[] { "New York", "New%20York", new string('界', 400) };
        var cut = Render<BradixTabs>(p => p.Add(c => c.DefaultValue, values[0]).AddChildContent(builder =>
        {
            foreach (var value in values)
            {
                builder.OpenComponent<BradixTabsTrigger>(0);
                builder.AddAttribute(1, nameof(BradixTabsTrigger.Value), value);
                builder.AddAttribute(2, nameof(BradixTabsTrigger.ChildContent), (RenderFragment)(child => child.AddContent(0, value)));
                builder.CloseComponent();
                builder.OpenComponent<BradixTabsContent>(3);
                builder.AddAttribute(4, nameof(BradixTabsContent.Value), value);
                builder.AddAttribute(5, nameof(BradixTabsContent.ChildContent), (RenderFragment)(child => child.AddContent(0, value)));
                builder.CloseComponent();
            }
        }));
        var ids = cut.FindAll("[role=tab]").Select(tab => tab.Id).ToArray();
        await Assert.That(ids.Distinct().Count()).IsEqualTo(3);
        await Assert.That(ids.Any(id => string.IsNullOrEmpty(id) || id.Any(char.IsWhiteSpace))).IsFalse();
        var active = cut.Find("[role=tab][aria-selected=true]");
        await Assert.That(cut.Find("[role=tabpanel]").Id).IsEqualTo(active.GetAttribute("aria-controls"));
        cut.Render();
        await Assert.That(cut.FindAll("[role=tab]").Select(tab => tab.Id).SequenceEqual(ids)).IsTrue();
    }

    [Test]
    [Arguments("tab1", 0)]
    [Arguments("tab3", 2)]
    [Arguments(null, 0)]
    public async ValueTask Tab_entry_targets_selected_or_first_enabled_trigger(string? value, int expectedIndex, CancellationToken cancellationToken)
    {
        var cut = Render(CreateTabs(defaultValue: value));
        var buttons = cut.FindAll("button");

        await Assert.That(buttons[expectedIndex].GetAttribute("tabindex")).IsEqualTo("0");
        await Assert.That(cut.FindAll("button[tabindex='0']")).HasSingleItem();
        await Assert.That(cut.Find("[role='tablist']").HasAttribute("tabindex")).IsFalse();
    }

    [Test]
    public async ValueTask Selection_only_refreshes_affected_tabs(CancellationToken cancellationToken)
    {
        int contentRenders = 0;
        var cut = Render(CreateTabs(defaultValue: "tab1", contentRendered: () => contentRenders++));
        var unrelated = cut.FindComponents<BradixTabsTrigger>()[1];
        int ownerRenders = contentRenders;
        int unrelatedRenders = unrelated.RenderCount;
        await cut.FindAll("button")[2].MouseDownAsync(new MouseEventArgs { Button = 0 });
        await Assert.That(contentRenders).IsEqualTo(ownerRenders);
        await Assert.That(unrelated.RenderCount).IsEqualTo(unrelatedRenders);
        await Assert.That(cut.FindAll("button")[2].GetAttribute("aria-selected")).IsEqualTo("true");
    }

    [Test]
    public async ValueTask Trigger_registration_and_ignored_keys_do_not_rerender_the_tabs_tree(CancellationToken cancellationToken)
    {
        var cut = Render(CreateTabs(defaultValue: "tab1"));
        var tabs = cut.FindComponent<BradixTabs>();
        var trigger = cut.FindComponent<BradixTabsTrigger>();
        int tabRenders = tabs.RenderCount;
        int renders = trigger.RenderCount;
        for (var i = 0; i < 20; i++)
            await trigger.Find("button").KeyDownAsync(new KeyboardEventArgs { Key = "Shift", ShiftKey = true });
        await Assert.That(trigger.RenderCount).IsEqualTo(renders);
        await Assert.That(tabs.RenderCount).IsEqualTo(tabRenders);
        await cut.FindAll("button")[2].MouseDownAsync(new MouseEventArgs { Button = 0 });
        await Assert.That(cut.FindAll("button")[2].GetAttribute("aria-selected")).IsEqualTo("true");
        await Assert.That(cut.Find("[role='tabpanel'][data-state='active']").TextContent).Contains("Content 3");
    }

    [Test]
    public async ValueTask Tabs_render_active_trigger_and_panel_relationships(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateTabs(defaultValue: "tab1"));

        IReadOnlyList<IElement> buttons = cut.FindAll("button");
        IElement tabList = cut.Find("[role='tablist']");
        IElement panel = cut.Find("[role='tabpanel']");

        await Assert.That(tabList.GetAttribute("aria-orientation")).IsEqualTo("horizontal");
        await Assert.That(buttons[0].GetAttribute("aria-selected")).IsEqualTo("true");
        await Assert.That(buttons[0].GetAttribute("data-state")).IsEqualTo("active");
        await Assert.That(buttons[0].GetAttribute("data-bradix-prevent-nonprimary-mousedown")).IsEqualTo("true");
        await Assert.That(buttons[1].GetAttribute("data-bradix-prevent-mousedown-when-disabled")).IsEqualTo("true");
        await Assert.That(panel.Id).IsEqualTo(buttons[0].GetAttribute("aria-controls"));
        await Assert.That(panel.GetAttribute("aria-labelledby")).IsEqualTo(buttons[0].Id);
    }

    [Test]
    public async ValueTask Manual_activation_does_not_switch_on_focus_but_does_on_enter(CancellationToken cancellationToken)
    {
        string? requestedValue = null;

        IRenderedComponent<ContainerFragment> cut = Render(CreateTabs(
            defaultValue: "tab1",
            activationMode: TabsActivationMode.Manual,
            onValueChange: EventCallback.Factory.Create<string?>(this, value => requestedValue = value)));

        IReadOnlyList<IElement> buttons = cut.FindAll("button");
        await buttons[2].FocusAsync();

        await Assert.That(cut.Markup).Contains("Content 1");
        await Assert.That(cut.Markup).DoesNotContain("Content 3");

        await buttons[2].KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        await Assert.That(requestedValue).IsEqualTo("tab3");
    }

    [Test]
    public async ValueTask Automatic_activation_switches_on_focus(CancellationToken cancellationToken)
    {
        string? requestedValue = null;

        IRenderedComponent<ContainerFragment> cut = Render(CreateTabs(
            defaultValue: "tab1",
            onValueChange: EventCallback.Factory.Create<string?>(this, value => requestedValue = value)));

        IReadOnlyList<IElement> buttons = cut.FindAll("button");
        await buttons[2].FocusAsync();

        await Assert.That(requestedValue).IsEqualTo("tab3");
    }

    [Test]
    public async ValueTask Force_mount_keeps_inactive_panel_present_but_inert(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateTabs(defaultValue: "tab1", forceMount: true));

        IElement tab2Panel = cut.Find("#" + cut.FindAll("button")[1].GetAttribute("aria-controls"));

        await Assert.That(tab2Panel.HasAttribute("hidden")).IsTrue();
        await Assert.That(tab2Panel.GetAttribute("aria-hidden")).IsEqualTo("true");
        await Assert.That(tab2Panel.HasAttribute("inert")).IsTrue();
        await Assert.That(tab2Panel.GetAttribute("tabindex")).IsEqualTo("-1");
        await Assert.That(tab2Panel.TextContent).Contains("Content 2");
    }

    [Test]
    public async ValueTask Inherited_direction_flips_horizontal_roving_focus_intent(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixDirectionProvider>(0);
            builder.AddAttribute(1, nameof(BradixDirectionProvider.Dir), "rtl");
            builder.AddAttribute(2, nameof(BradixDirectionProvider.ChildContent), (RenderFragment) (contentBuilder =>
            {
                CreateTabs(defaultValue: "tab1")(contentBuilder);
            }));
            builder.CloseComponent();
        });

        IReadOnlyList<IElement> buttons = cut.FindAll("button");
        await buttons[0].KeyDownAsync(new KeyboardEventArgs { Key = "ArrowLeft" });
        await Assert.That(buttons[0].GetAttribute("data-bradix-roving-dir")).IsEqualTo("rtl");
        // The browser bridge performs navigation; bUnit supplies its resulting focus event.
        await buttons[2].FocusAsync();
        buttons = cut.FindAll("button");

        await Assert.That(buttons[0].GetAttribute("tabindex")).IsEqualTo("-1");
        await Assert.That(buttons[2].GetAttribute("tabindex")).IsEqualTo("0");
    }

    [Test]
    public async ValueTask Local_ltr_direction_overrides_inherited_rtl_direction(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixDirectionProvider>(0);
            builder.AddAttribute(1, nameof(BradixDirectionProvider.Dir), "rtl");
            builder.AddAttribute(2, nameof(BradixDirectionProvider.ChildContent), (RenderFragment) (contentBuilder =>
            {
                CreateTabs(defaultValue: "tab1", dir: "ltr")(contentBuilder);
            }));
            builder.CloseComponent();
        });

        IReadOnlyList<IElement> buttons = cut.FindAll("button");
        await buttons[0].KeyDownAsync(new KeyboardEventArgs { Key = "ArrowRight" });
        await Assert.That(buttons[0].GetAttribute("data-bradix-roving-dir")).IsEqualTo("ltr");
        await buttons[2].FocusAsync();
        buttons = cut.FindAll("button");

        await Assert.That(cut.Find("[role='tablist']").ParentElement?.GetAttribute("dir")).IsEqualTo("ltr");
        await Assert.That(buttons[0].GetAttribute("tabindex")).IsEqualTo("-1");
        await Assert.That(buttons[2].GetAttribute("tabindex")).IsEqualTo("0");
    }

    [Test]
    public async ValueTask Vertical_tabs_root_and_roving_focus_expose_vertical_orientation(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateTabs(defaultValue: "tab1", orientation: Orientation.Vertical));

        await Assert.That(cut.Find("[role='tablist']").ParentElement?.GetAttribute("data-orientation")).IsEqualTo("vertical");
        await Assert.That(cut.Find("[role='tablist']").GetAttribute("aria-orientation")).IsEqualTo("vertical");
    }

    private static RenderFragment CreateTabs(string? defaultValue = null, TabsActivationMode? activationMode = null, EventCallback<string?> onValueChange = default,
        bool forceMount = false, Orientation? orientation = null, string? dir = null, Action? contentRendered = null)
    {
        return builder =>
        {
            builder.OpenComponent<BradixTabs>(0);

            if (defaultValue is not null)
                builder.AddAttribute(1, nameof(BradixTabs.DefaultValue), defaultValue);

            builder.AddAttribute(2, nameof(BradixTabs.ActivationMode), (object) (activationMode ?? TabsActivationMode.Automatic));
            builder.AddAttribute(6, nameof(BradixTabs.Orientation), (object) (orientation ?? Orientation.Horizontal));

            if (dir is not null)
                builder.AddAttribute(7, nameof(BradixTabs.Dir), dir);

            if (onValueChange.HasDelegate)
                builder.AddAttribute(3, nameof(BradixTabs.OnValueChange), onValueChange);

            builder.AddAttribute(4, nameof(BradixTabs.ChildContent), (RenderFragment) (contentBuilder =>
            {
                contentRendered?.Invoke();
                contentBuilder.OpenComponent<BradixTabsList>(0);
                contentBuilder.AddAttribute(1, nameof(BradixTabsList.ChildContent), (RenderFragment) (listBuilder =>
                {
                    RenderTrigger(listBuilder, 0, "tab1");
                    RenderTrigger(listBuilder, 10, "tab2", disabled: true);
                    RenderTrigger(listBuilder, 20, "tab3");
                }));
                contentBuilder.CloseComponent();

                RenderContent(contentBuilder, 30, "tab1", forceMount);
                RenderContent(contentBuilder, 40, "tab2", forceMount);
                RenderContent(contentBuilder, 50, "tab3", forceMount);
            }));
            builder.CloseComponent();
        };
    }

    private static void RenderTrigger(RenderTreeBuilder builder, int sequence, string value, bool disabled = false)
    {
        builder.OpenComponent<BradixTabsTrigger>(sequence);
        builder.AddAttribute(sequence + 1, nameof(BradixTabsTrigger.Value), value);
        builder.AddAttribute(sequence + 2, nameof(BradixTabsTrigger.Disabled), disabled);
        builder.AddAttribute(sequence + 3, nameof(BradixTabsTrigger.ChildContent), (RenderFragment) (contentBuilder =>
        {
            contentBuilder.AddContent(0, value);
        }));
        builder.CloseComponent();
    }

    private static void RenderContent(RenderTreeBuilder builder, int sequence, string value, bool forceMount)
    {
        builder.OpenComponent<BradixTabsContent>(sequence);
        builder.AddAttribute(sequence + 1, nameof(BradixTabsContent.Value), value);
        builder.AddAttribute(sequence + 2, nameof(BradixTabsContent.ForceMount), forceMount);
        builder.AddAttribute(sequence + 3, nameof(BradixTabsContent.ChildContent), (RenderFragment) (contentBuilder =>
        {
            contentBuilder.AddContent(0, $"Content {value[^1]}");
        }));
        builder.CloseComponent();
    }
}
