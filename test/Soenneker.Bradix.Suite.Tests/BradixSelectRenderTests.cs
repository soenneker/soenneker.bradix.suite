using System.Text.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using System.Threading;

namespace Soenneker.Bradix.Suite.Tests;

public sealed class BradixSelectRenderTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;

    public BradixSelectRenderTests()
    {
        _module = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix.js");
        _module.SetupVoid("registerDismissableLayer", _ => true).SetVoidResult();
        _module.SetupVoid("updateDismissableLayer", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterDismissableLayer", _ => true).SetVoidResult();
        _module.SetupVoid("registerDismissableLayerBranch", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterDismissableLayerBranch", _ => true).SetVoidResult();
        _module.SetupVoid("registerPopperContent", _ => true).SetVoidResult();
        _module.SetupVoid("updatePopperContent", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterPopperContent", _ => true).SetVoidResult();
        _module.SetupVoid("registerSelectItemAlignedPosition", _ => true).SetVoidResult();
        _module.SetupVoid("updateSelectItemAlignedPosition", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterSelectItemAlignedPosition", _ => true).SetVoidResult();
        _module.SetupVoid("registerSelectViewport", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterSelectViewport", _ => true).SetVoidResult();
        _module.SetupVoid("scrollSelectViewportByItem", _ => true).SetVoidResult();
        _module.SetupVoid("registerSelectContentPointerTracker", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterSelectContentPointerTracker", _ => true).SetVoidResult();
        _module.SetupVoid("registerSelectContentKeyboard", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterSelectContentKeyboard", _ => true).SetVoidResult();
        _module.SetupVoid("registerSelectWindowDismiss", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterSelectWindowDismiss", _ => true).SetVoidResult();
        _module.SetupVoid("registerHideOthers", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterHideOthers", _ => true).SetVoidResult();
        _module.SetupVoid("registerPresence", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterPresence", _ => true).SetVoidResult();
        _module.SetupVoid("waitForPresenceCallbacks", _ => true).SetVoidResult();
        _module.SetupVoid("mountPortal", _ => true).SetVoidResult();
        _module.SetupVoid("unmountPortal", _ => true).SetVoidResult();
        _module.SetupVoid("registerFocusGuards", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterFocusGuards", _ => true).SetVoidResult();
        _module.SetupVoid("registerFocusScope", _ => true).SetVoidResult();
        _module.SetupVoid("updateFocusScope", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterFocusScope", _ => true).SetVoidResult();
        _module.SetupVoid("registerRemoveScroll", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterRemoveScroll", _ => true).SetVoidResult();
        _module.SetupVoid("registerDelegatedInteraction", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterDelegatedInteraction", _ => true).SetVoidResult();
        _module.SetupVoid("focusElementPreventScroll", _ => true).SetVoidResult();
        _module.SetupVoid("scrollElementIntoViewNearest", _ => true).SetVoidResult();
        _module.SetupVoid("syncSelectBubbleInputValue", _ => true).SetVoidResult();
        _module.SetupVoid("registerSelectBubbleInput", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterSelectBubbleInput", _ => true).SetVoidResult();
        _module.Setup<bool>("isFormControl", _ => true).SetResult(true);
        _module.Setup<string>("getTextContent", _ => true).SetResult("Fruit");
        _module.Setup<string>("observeTextContent", _ => true).SetResult("Fruit");
        _module.SetupVoid("unobserveTextContent", _ => true).SetVoidResult();
        _module.Setup<JsonElement?>("getPresenceState", _ => true)
            .SetResult(JsonSerializer.SerializeToElement(new BradixPresenceSnapshot { AnimationName = "fade-out", Display = "block" }, BradixInteropJsonContext.Default.BradixPresenceSnapshot));

        _module.SetupVoid("registerAssociatedFormReset", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterAssociatedFormReset", _ => true).SetVoidResult();
        Services.AddBradixTestInterops();
    }

    [Test]
    public async Task Item_values_with_whitespace_have_valid_unique_label_ids()
    {
        var cut = Render<BradixSelect>(p => p.AddChildContent(builder =>
        {
            foreach (var value in new[] { "New York", "New\tYork" })
            {
                builder.OpenComponent<BradixSelectItem>(0);
                builder.AddAttribute(1, nameof(BradixSelectItem.Value), value);
                builder.AddAttribute(2, nameof(BradixSelectItem.TextValue), value);
                builder.AddAttribute(3, nameof(BradixSelectItem.ChildContent), (RenderFragment)(child =>
                {
                    child.OpenComponent<BradixSelectItemText>(0);
                    child.AddAttribute(1, nameof(BradixSelectItemText.ChildContent), (RenderFragment)(text => text.AddContent(0, value)));
                    child.CloseComponent();
                }));
                builder.CloseComponent();
            }
        }));
        var ids = cut.FindAll("[role=option]").Select(item => item.GetAttribute("aria-labelledby")!).ToArray();
        await Assert.That(ids.Length).IsEqualTo(2);
        await Assert.That(ids.Distinct().Count()).IsEqualTo(2);
        foreach (var id in ids)
        {
            await Assert.That(id.Any(char.IsWhiteSpace)).IsFalse();
            await Assert.That(cut.FindAll($"[id='{id}']").Count).IsEqualTo(1);
        }
    }

    [Test]
    public async Task Changing_form_rebinds_reset_without_reregistering_on_unchanged_renders()
    {
        var cut = Render<BradixSelect>(p => p.Add(c => c.Form, "first").AddChildContent<BradixSelectTrigger>());
        cut.Render(p => p.Add(c => c.Form, "second"));
        cut.Render();
        var calls = _module.Invocations["registerAssociatedFormReset"];
        await Assert.That(calls.Count).IsEqualTo(2);
        await Assert.That(calls.Last().Arguments.Last()).IsEqualTo("second");
    }

    [Test]
    public async Task Clearing_controlled_value_does_not_restore_default()
    {
        var cut = Render<BradixSelect>(p => p.Add(c => c.DefaultValue, "default")
            .Add(c => c.Value, "chosen").Add(c => c.ValueChanged, (string? _) => {})
            .AddChildContent<BradixSelectTrigger>());
        cut.Render(p => p.Add(c => c.Value, (string?)null));
        var lastSync = _module.Invocations["syncSelectBubbleInputValue"].Last();
        await Assert.That(lastSync.Arguments[1]).IsNull();
    }

    [Test]
    public async ValueTask Changing_item_value_replaces_registration_and_explicit_text(CancellationToken cancellationToken)
    {
        string value = "one";
        string text = "First";
        var cut = Render<BradixSelect>(p => p.AddChildContent(builder =>
        {
            builder.OpenComponent<BradixSelectItem>(0);
            builder.AddAttribute(1, nameof(BradixSelectItem.Value), value);
            builder.AddAttribute(2, nameof(BradixSelectItem.TextValue), text);
            builder.CloseComponent();
        }));
        await Assert.That(cut.Find("option[value=one]").TextContent).IsEqualTo("First");
        value = "two";
        text = "Second";
        cut.Render();
        await Assert.That(cut.FindAll("option[value=one]").Count).IsEqualTo(0);
        await Assert.That(cut.Find("option[value=two]").TextContent).IsEqualTo("Second");
        text = "Updated";
        cut.Render();
        await Assert.That(cut.Find("option[value=two]").TextContent).IsEqualTo("Updated");
        cut.Render(p => p.Add(c => c.ChildContent, (RenderFragment?)null));
        await Assert.That(cut.FindAll("option[value=two]").Count).IsEqualTo(0);
    }

    [Test]
    public async ValueTask Each_select_group_has_its_own_label_id(CancellationToken cancellationToken)
    {
        var cut = Render<BradixSelect>(p => p.AddChildContent(builder =>
        {
            for (var i = 0; i < 2; i++)
            {
                builder.OpenComponent<BradixSelectGroup>(0);
                builder.AddAttribute(1, nameof(BradixSelectGroup.ChildContent), (RenderFragment)(child =>
                {
                    child.OpenComponent<BradixSelectLabel>(0);
                    child.CloseComponent();
                }));
                builder.CloseComponent();
            }
        }));
        var groups = cut.FindAll("[role='group']");
        await Assert.That(groups[0].GetAttribute("aria-labelledby")).IsNotEqualTo(groups[1].GetAttribute("aria-labelledby"));
        foreach (var group in groups)
            await Assert.That(group.FirstElementChild!.Id).IsEqualTo(group.GetAttribute("aria-labelledby"));
    }

    [Test]
    public async ValueTask Controlled_select_keeps_selection_and_label_until_owner_accepts_change(CancellationToken cancellationToken)
    {
        string? requested = null;
        var cut = Render<BradixSelect>(p => p
            .Add(c => c.Value, "orange")
            .Add(c => c.ValueChanged, value => requested = value)
            .AddChildContent(builder =>
            {
                RenderItem(builder, 0, "orange", "Orange");
                RenderItem(builder, 10, "lime", "Lime");
                builder.OpenComponent<BradixSelectValue>(20);
                builder.CloseComponent();
            }));

        IElement lime = cut.FindAll("[role=option]")[1];
        await lime.FocusAsync(new FocusEventArgs());
        await lime.KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        await Assert.That(requested).IsEqualTo("lime");
        await Assert.That(cut.FindAll("[role=option]")[0].GetAttribute("data-state")).IsEqualTo("checked");
        await Assert.That(cut.FindComponent<BradixSelectValue>().Markup).Contains("Orange");

        cut.Render(p => p.Add(c => c.Value, "lime"));
        await Assert.That(cut.FindAll("[role=option]")[1].GetAttribute("data-state")).IsEqualTo("checked");
        await Assert.That(cut.FindComponent<BradixSelectValue>().Markup).Contains("Lime");
    }

    [Test]
    public async ValueTask Focus_changes_do_not_render_select_or_unrelated_items(CancellationToken cancellationToken)
    {
        var cut = Render<FocusCountingSelect>(p => p.AddChildContent(builder =>
        {
            RenderItem(builder, 0, "orange", "Orange");
            RenderItem(builder, 10, "apple", "Apple");
            RenderItem(builder, 20, "banana", "Banana");
        }));
        await cut.InvokeAsync(async () => { await Task.Yield(); });
        var select = cut;
        var items = cut.FindComponents<BradixSelectItem>();
        var next = items[1];
        int selectRenders = select.Instance.CompletedRenders;
        int otherRenders = items[2].RenderCount;

        await next.Find("[role=option]").FocusAsync(new FocusEventArgs());

        await Assert.That(select.Instance.CompletedRenders).IsEqualTo(selectRenders);
        await Assert.That(items[2].RenderCount).IsEqualTo(otherRenders);
        await Assert.That(next.Find("[role=option]").HasAttribute("data-highlighted")).IsTrue();
        int focusCalls = _module.Invocations.Count(i => i.Identifier == "focusElementPreventScroll");
        int itemRenders = next.RenderCount;
        await next.Find("[role=option]").PointerMoveAsync(new PointerEventArgs { PointerType = "mouse" });
        await next.Find("[role=option]").PointerMoveAsync(new PointerEventArgs { PointerType = "mouse" });
        await Assert.That(_module.Invocations.Count(i => i.Identifier == "focusElementPreventScroll")).IsEqualTo(focusCalls);
        await Assert.That(next.RenderCount).IsEqualTo(itemRenders);
    }

    [Test]
    public async ValueTask Text_observer_updates_selected_text_without_rereading_on_render_and_disconnects(CancellationToken cancellationToken)
    {
        var cut = Render<BradixSelect>(p => p.Add(c => c.DefaultValue, "fruit").AddChildContent(builder =>
        {
            builder.OpenComponent<BradixSelectItem>(0);
            builder.AddAttribute(1, nameof(BradixSelectItem.Value), "fruit");
            builder.AddAttribute(2, nameof(BradixSelectItem.ChildContent), (RenderFragment)(child =>
            {
                child.OpenComponent<BradixSelectItemText>(0);
                child.AddAttribute(1, nameof(BradixSelectItemText.ChildContent), (RenderFragment)(text => text.AddContent(0, "Fruit")));
                child.CloseComponent();
            }));
            builder.CloseComponent();
            builder.OpenComponent<BradixSelectValue>(3);
            builder.CloseComponent();
        }));
        var invocation = _module.Invocations.Single(i => i.Identifier == "observeTextContent");
        object reference = invocation.Arguments[1]!;
        object observer = reference.GetType().GetProperty("Value")!.GetValue(reference)!;
        await cut.InvokeAsync(() => (Task)observer.GetType().GetMethod("OnTextContentChanged")!.Invoke(observer, ["Updated fruit"])!);
        await Assert.That(cut.Find("option[value=fruit]").TextContent).IsEqualTo("Updated fruit");
        var selectedText = cut.FindComponent<BradixSelectValue>();
        await Assert.That(selectedText.Find("span").TextContent).IsEqualTo("Updated fruit");
        await cut.InvokeAsync(() => (Task)observer.GetType().GetMethod("OnTextContentChanged")!.Invoke(observer, [string.Empty])!);
        await Assert.That(selectedText.Find("span").TextContent).IsEqualTo(string.Empty);
        cut.Render();
        await Assert.That(_module.Invocations.Count(i => i.Identifier == "observeTextContent")).IsEqualTo(1);
        await Assert.That(_module.Invocations.Count(i => i.Identifier == "getTextContent")).IsEqualTo(0);
        cut.Render(p => p.Add(c => c.ChildContent, (RenderFragment?)null));
        await Assert.That(_module.Invocations.Count(i => i.Identifier == "unobserveTextContent")).IsEqualTo(1);
    }

    [Test]
    public async ValueTask Closed_select_defers_content_and_item_interop(CancellationToken cancellationToken)
    {
        _ = Render(CreateSelect());

        await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "registerSelectViewport")).IsFalse();
        await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "registerSelectItemAlignedPosition")).IsFalse();
        await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "registerSelectWindowDismiss")).IsFalse();
        await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "getTextContent")).IsFalse();
    }

    [Test]
    [Arguments("ArrowDown")]
    [Arguments(" ")]
    [Arguments("Enter")]
    public async ValueTask Activation_key_opens_content_and_links_ids(string key, CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect());
        IElement trigger = cut.Find("button[role='combobox']");

        await trigger.KeyDownAsync(new KeyboardEventArgs { Key = key });

        await cut.WaitForAssertionAsync(async () =>
        {
            IElement content = cut.Find("[role='listbox']");
            await Assert.That(trigger.GetAttribute("aria-expanded")).IsEqualTo("true");
            await Assert.That(trigger.GetAttribute("aria-controls")).IsEqualTo(content.Id);
            await Assert.That(content.GetAttribute("data-state")).IsEqualTo("open");
        });

        await Assert.That(trigger.HasAttribute("aria-haspopup")).IsFalse();
    }

    [Test]
    public async ValueTask Primary_mouse_pointer_down_opens_content_from_delegated_trigger_path(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect());
        IRenderedComponent<BradixSelectTrigger> trigger = cut.FindComponent<BradixSelectTrigger>();

        await cut.InvokeAsync(() => trigger.Instance.HandleDelegatedPointerDown(new BradixDelegatedMouseEvent
        {
            Button = 0,
            PageX = 12,
            PageY = 24,
            PointerType = "mouse"
        }));

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.Find("button[role='combobox']").GetAttribute("aria-expanded")).IsEqualTo("true");
            await Assert.That(cut.Find("[role='listbox']").GetAttribute("data-state")).IsEqualTo("open");
        });
    }

    [Test]
    public async ValueTask Open_select_disables_outside_pointer_events(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect());
        IRenderedComponent<BradixSelectTrigger> trigger = cut.FindComponent<BradixSelectTrigger>();

        await cut.InvokeAsync(() => trigger.Instance.HandleDelegatedPointerDown(new BradixDelegatedMouseEvent
        {
            Button = 0,
            PageX = 12,
            PageY = 24,
            PointerType = "mouse"
        }));

        await cut.WaitForAssertionAsync(async () =>
        {
            JSRuntimeInvocation invocation = _module.Invocations.Last(call => call.Identifier == "registerDismissableLayer");
            await Assert.That(invocation.Arguments[2] is true).IsTrue();
        });
    }

    [Test]
    public async ValueTask Open_select_hides_outside_content(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect());
        IRenderedComponent<BradixSelectTrigger> trigger = cut.FindComponent<BradixSelectTrigger>();

        await cut.InvokeAsync(() => trigger.Instance.HandleDelegatedPointerDown(new BradixDelegatedMouseEvent
        {
            Button = 0,
            PageX = 12,
            PageY = 24,
            PointerType = "mouse"
        }));

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "registerHideOthers")).IsTrue();
        });
    }

    [Test]
    public async ValueTask Open_select_registers_focus_guards_and_remove_scroll(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect());
        IRenderedComponent<BradixSelectTrigger> trigger = cut.FindComponent<BradixSelectTrigger>();

        await cut.InvokeAsync(() => trigger.Instance.HandleDelegatedPointerDown(new BradixDelegatedMouseEvent
        {
            Button = 0,
            PageX = 12,
            PageY = 24,
            PointerType = "mouse"
        }));

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "registerFocusGuards")).IsTrue();
            await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "registerRemoveScroll")).IsTrue();
        });
    }

    [Test]
    public async ValueTask Trigger_typeahead_wraps_past_the_last_registered_item(CancellationToken cancellationToken)
    {
        var cut = Render(CreateSelect(defaultValue: "lime"));
        var trigger = cut.Find("button[role='combobox']");
        await trigger.KeyDownAsync(new KeyboardEventArgs { Key = "o" });
        await cut.WaitForAssertionAsync(async () => await Assert.That(trigger.TextContent).Contains("Orange"));
    }

    [Test]
    public async ValueTask Trigger_typeahead_selects_next_match_while_closed(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultValue: "orange"));
        IElement trigger = cut.Find("button[role='combobox']");

        await trigger.KeyDownAsync(new KeyboardEventArgs { Key = "l" });

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(trigger.TextContent).Contains("Lime");
            await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "syncSelectBubbleInputValue")).IsTrue();
        });
    }

    [Test]
    public async ValueTask Selecting_item_updates_value_and_closes_content(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultOpen: true, defaultValue: "orange"));

        IElement lime = cut.FindAll("[role='option']").First(item => item.TextContent.Contains("Lime"));

        await cut.InvokeAsync(() => cut.FindComponent<BradixSelectContent>().Instance.HandleOptionActivation(lime.GetAttribute("data-value")));

        await cut.WaitForAssertionAsync(async () =>
        {
            IElement trigger = cut.Find("button[role='combobox']");
            await Assert.That(trigger.TextContent).Contains("Lime");
            await Assert.That(cut.Markup).DoesNotContain("[role='listbox']");
        });
    }

    [Test]
    public async ValueTask Space_does_not_select_item_while_typeahead_is_active(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultOpen: true, defaultValue: "orange"));
        IRenderedComponent<BradixSelectContent> content = cut.FindComponent<BradixSelectContent>();

        await cut.InvokeAsync(() => content.Instance.HandleDelegatedContentKeyDown(new BradixDelegatedKeyboardEvent
        {
            Key = "l"
        }));
        await cut.InvokeAsync(() => content.Instance.HandleDelegatedContentKeyDown(new BradixDelegatedKeyboardEvent { Key = " " }));

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.Find("button[role='combobox']").TextContent).Contains("Orange");
            await Assert.That(cut.FindAll("[role='listbox']")).IsNotEmpty();
        });
    }

    [Test]
    public async ValueTask Page_up_and_page_down_move_focus_to_first_and_last_items(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultOpen: true, defaultValue: "orange"));
        IRenderedComponent<BradixSelectContent> content = cut.FindComponent<BradixSelectContent>();

        await cut.InvokeAsync(() => content.Instance.HandleDelegatedContentKeyDown(new BradixDelegatedKeyboardEvent
        {
            Key = "PageDown"
        }));

        await cut.WaitForAssertionAsync(async () =>
        {
            IReadOnlyList<IElement> items = cut.FindAll("[role='option']");
            await Assert.That(items[0].HasAttribute("data-highlighted")).IsFalse();
            await Assert.That(items[1].HasAttribute("data-highlighted")).IsFalse();
            await Assert.That(items[2].HasAttribute("data-highlighted")).IsTrue();
        });

        await cut.InvokeAsync(() => content.Instance.HandleDelegatedContentKeyDown(new BradixDelegatedKeyboardEvent
        {
            Key = "PageUp"
        }));

        await cut.WaitForAssertionAsync(async () =>
        {
            IReadOnlyList<IElement> items = cut.FindAll("[role='option']");
            await Assert.That(items[0].HasAttribute("data-highlighted")).IsTrue();
            await Assert.That(items[1].HasAttribute("data-highlighted")).IsFalse();
            await Assert.That(items[2].HasAttribute("data-highlighted")).IsFalse();
        });

        await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "scrollElementIntoViewNearest")).IsTrue();
    }

    [Test]
    public async ValueTask Content_typeahead_scrolls_newly_focused_item_into_view(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultOpen: true, defaultValue: "orange"));
        await cut.InvokeAsync(() => cut.FindComponent<BradixSelectContent>().Instance.HandleDelegatedContentKeyDown(new BradixDelegatedKeyboardEvent { Key = "s" }));

        await cut.WaitForAssertionAsync(async () =>
        {
            IReadOnlyList<IElement> items = cut.FindAll("[role='option']");
            await Assert.That(items[0].HasAttribute("data-highlighted")).IsFalse();
            await Assert.That(items[1].HasAttribute("data-highlighted")).IsFalse();
            await Assert.That(items[2].HasAttribute("data-highlighted")).IsTrue();
            await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "scrollElementIntoViewNearest")).IsTrue();
        });
    }

    [Test]
    public async ValueTask Hidden_native_select_tracks_selected_option(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultValue: "lime"));

        await cut.WaitForAssertionAsync(async () =>
        {
            IElement hiddenSelect = cut.Find("select[aria-hidden='true']");
            await Assert.That(hiddenSelect.GetAttribute("name")).IsEqualTo("fruit");
            await Assert.That(_module.Invocations.Any(invocation =>
                invocation.Identifier == "syncSelectBubbleInputValue" &&
                invocation.Arguments.Any(argument => string.Equals(argument?.ToString(), "lime", StringComparison.Ordinal)))).IsTrue();
        });
    }

    [Test]
    public async ValueTask Default_content_uses_item_aligned_position_and_group_label_wiring(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultOpen: true));

        await cut.WaitForAssertionAsync(async () =>
        {
            IElement positionWrapper = cut.Find("[data-radix-select-position='item-aligned']");
            IElement group = cut.Find("[role='group']");
            string? labelId = group.GetAttribute("aria-labelledby");
            await Assert.That(string.IsNullOrWhiteSpace(labelId)).IsFalse();
            IElement label = cut.Find($"#{labelId}");

            await Assert.That(positionWrapper).IsNotNull();
            await Assert.That(group.GetAttribute("aria-labelledby")).IsEqualTo(label.Id);
            await Assert.That(label.TextContent).IsEqualTo("Fruit");
        });
    }

    [Test]
    public async ValueTask Popper_position_forwards_collision_boundary_selectors_and_sticky(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultOpen: true, position: SelectPosition.Popper, configureContent: content =>
        {
            content.AddAttribute(20, nameof(BradixSelectContent.CollisionBoundarySelector), "#select-boundary-a");
            content.AddAttribute(21, nameof(BradixSelectContent.CollisionBoundarySelectors), new[] { "#select-boundary-b", "#select-boundary-a" });
            content.AddAttribute(22, nameof(BradixSelectContent.Sticky), "always");
        }));

        await cut.WaitForAssertionAsync(async () =>
        {
            JSRuntimeInvocation invocation = _module.Invocations.Single(call => call.Identifier == "registerPopperContent");
            object? options = invocation.Arguments[4];
            var selectors = ((JsonElement)options!).GetProperty("collisionBoundarySelectors").EnumerateArray().Select(item => item.GetString()!).ToArray();
            var sticky = ((JsonElement)options!).GetProperty("sticky").GetString();

            await Assert.That(selectors).IsEquivalentTo(["#select-boundary-a", "#select-boundary-b", "#select-boundary-a"]);
            await Assert.That(sticky).IsEqualTo("always");
        });
    }


    [Test]
    public async ValueTask Scroll_buttons_follow_viewport_metrics(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultOpen: true, includeScrollButtons: true));
        BradixSelectContent content = cut.FindComponent<BradixSelectContent>().Instance;

        await content.HandleViewportMetricsChanged(0, 400, 120);

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.FindAll("[data-radix-select-scroll-up-button]")).IsEmpty();
            await Assert.That(cut.FindAll("[data-radix-select-scroll-down-button]")).HasSingleItem();
        });

        await content.HandleViewportMetricsChanged(40, 400, 120);

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.FindAll("[data-radix-select-scroll-up-button]")).HasSingleItem();
            await Assert.That(cut.FindAll("[data-radix-select-scroll-down-button]")).HasSingleItem();
        });
    }

    [Test]
    public async ValueTask Pointer_guard_suppresses_first_mouse_pointerup_selection(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultOpen: true, defaultValue: "orange"));
        BradixSelectContent content = cut.FindComponent<BradixSelectContent>().Instance;

        await content.HandleTriggerPointerGuardResult(suppressSelection: true, shouldClose: false);

        await cut.FindAll("[role='option']").First(item => item.TextContent.Contains("Lime"))
                 .TriggerEventAsync("onpointerup", new PointerEventArgs { PointerType = "mouse" });

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.Find("button[role='combobox']").TextContent).Contains("Orange");
            await Assert.That(cut.FindAll("[role='listbox']")).IsNotEmpty();
        });
    }

    [Test]
    public async ValueTask Pointer_guard_closes_when_pointerup_occurs_outside_content(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultOpen: true, defaultValue: "orange"));
        BradixSelectContent content = cut.FindComponent<BradixSelectContent>().Instance;

        await content.HandleTriggerPointerGuardResult(suppressSelection: false, shouldClose: true);

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.Find("button[role='combobox']").GetAttribute("aria-expanded")).IsEqualTo("false");
            await Assert.That(cut.FindAll("[role='listbox'][data-state='open']")).IsEmpty();
        });
    }

    [Test]
    public async ValueTask Window_dismiss_closes_open_content(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultOpen: true, defaultValue: "orange"));
        BradixSelectContent content = cut.FindComponent<BradixSelectContent>().Instance;

        await content.HandleWindowDismiss();

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.Find("button[role='combobox']").GetAttribute("aria-expanded")).IsEqualTo("false");
            await Assert.That(cut.Find("[role='listbox']").GetAttribute("data-state")).IsEqualTo("closed");
        });
    }

    [Test]
    public async ValueTask Select_can_reopen_after_closing(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateSelect(defaultValue: "orange"));
        IRenderedComponent<BradixSelectTrigger> trigger = cut.FindComponent<BradixSelectTrigger>();

        await cut.InvokeAsync(() => trigger.Instance.HandleDelegatedPointerDown(new BradixDelegatedMouseEvent
        {
            Button = 0,
            PageX = 12,
            PageY = 24,
            PointerType = "mouse"
        }));

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.FindAll("[role='listbox']")).HasSingleItem();
        });

        BradixSelectContent content = cut.FindComponent<BradixSelectContent>().Instance;
        await cut.InvokeAsync(() => content.HandleWindowDismiss());

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.Find("button[role='combobox']").GetAttribute("aria-expanded")).IsEqualTo("false");
            await Assert.That(cut.Find("[role='listbox']").GetAttribute("data-state")).IsEqualTo("closed");
        });

        trigger = cut.FindComponent<BradixSelectTrigger>();
        await cut.InvokeAsync(() => trigger.Instance.HandleDelegatedPointerDown(new BradixDelegatedMouseEvent
        {
            Button = 0,
            PageX = 48,
            PageY = 72,
            PointerType = "mouse"
        }));

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.Find("[role='listbox']").GetAttribute("data-state")).IsEqualTo("open");
        });
    }

    [Test]
    public async ValueTask Detailed_close_auto_focus_can_prevent_select_trigger_refocus(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixSelect>(0);
            builder.AddAttribute(1, nameof(BradixSelect.DefaultOpen), true);
            builder.AddAttribute(2, nameof(BradixSelect.ChildContent), (RenderFragment)(content =>
            {
                content.OpenComponent<BradixSelectTrigger>(0);
                content.AddAttribute(1, nameof(BradixSelectTrigger.ChildContent), (RenderFragment)(trigger => trigger.AddContent(0, "Trigger")));
                content.CloseComponent();

                content.OpenComponent<BradixSelectPortal>(2);
                content.AddAttribute(3, nameof(BradixSelectPortal.ChildContent), (RenderFragment)(portal =>
                {
                    portal.OpenComponent<BradixSelectContent>(0);
                    portal.AddAttribute(1, nameof(BradixSelectContent.OnCloseAutoFocusDetailed),
                        EventCallback.Factory.Create<BradixAutoFocusEventArgs>(this, args => args.PreventDefault()));
                    portal.AddAttribute(2, nameof(BradixSelectContent.ChildContent), (RenderFragment)(selectContent =>
                    {
                        selectContent.OpenComponent<BradixSelectViewport>(0);
                        selectContent.AddAttribute(1, nameof(BradixSelectViewport.ChildContent), (RenderFragment)(viewport =>
                        {
                            RenderItem(viewport, 0, "orange", "Orange");
                        }));
                        selectContent.CloseComponent();
                    }));
                    portal.CloseComponent();
                }));
                content.CloseComponent();
            }));
            builder.CloseComponent();
        });

        IRenderedComponent<BradixFocusScope> focusScope = cut.FindComponent<BradixFocusScope>();
        bool prevented = await cut.InvokeAsync(() => focusScope.Instance.HandleUnmountAutoFocus());

        await Assert.That(prevented).IsTrue();
    }

    private static RenderFragment CreateSelect(bool defaultOpen = false, string? defaultValue = null, SelectPosition? position = null, bool includeScrollButtons = false,
        Action<RenderTreeBuilder>? configureContent = null)
    {
        return builder =>
        {
            builder.OpenComponent<BradixSelect>(0);
            builder.AddAttribute(1, nameof(BradixSelect.DefaultOpen), defaultOpen);
            builder.AddAttribute(2, nameof(BradixSelect.DefaultValue), defaultValue);
            builder.AddAttribute(3, nameof(BradixSelect.Name), "fruit");
            builder.AddAttribute(4, nameof(BradixSelect.ChildContent), (RenderFragment)(content =>
            {
                content.OpenComponent<BradixSelectTrigger>(0);
                content.AddAttribute(1, nameof(BradixSelectTrigger.ChildContent), (RenderFragment)(trigger =>
                {
                    trigger.OpenComponent<BradixSelectValue>(0);
                    trigger.AddAttribute(1, nameof(BradixSelectValue.Placeholder), (RenderFragment)(placeholder => placeholder.AddContent(0, "Choose fruit")));
                    trigger.CloseComponent();
                    trigger.OpenComponent<BradixSelectIcon>(2);
                    trigger.CloseComponent();
                }));
                content.CloseComponent();

                content.OpenComponent<BradixSelectPortal>(5);
                content.AddAttribute(6, nameof(BradixSelectPortal.ChildContent), (RenderFragment)(portal =>
                {
                    portal.OpenComponent<BradixSelectContent>(0);
                    if (position is not null)
                        portal.AddAttribute(1, nameof(BradixSelectContent.Position), (object)position);

                    configureContent?.Invoke(portal);

                    portal.AddAttribute(1, nameof(BradixSelectContent.ChildContent), (RenderFragment)(selectContent =>
                    {
                        if (includeScrollButtons)
                        {
                            selectContent.OpenComponent<BradixSelectScrollUpButton>(0);
                            selectContent.AddAttribute(1, nameof(BradixSelectScrollUpButton.ChildContent), (RenderFragment)(button => button.AddContent(0, "Up")));
                            selectContent.CloseComponent();
                        }

                        selectContent.OpenComponent<BradixSelectViewport>(0);
                        selectContent.AddAttribute(1, nameof(BradixSelectViewport.ChildContent), (RenderFragment)(viewport =>
                        {
                            viewport.OpenComponent<BradixSelectGroup>(0);
                            viewport.AddAttribute(1, nameof(BradixSelectGroup.ChildContent), (RenderFragment)(group =>
                            {
                                group.OpenComponent<BradixSelectLabel>(0);
                                group.AddAttribute(1, nameof(BradixSelectLabel.ChildContent), (RenderFragment)(label => label.AddContent(0, "Fruit")));
                                group.CloseComponent();

                                RenderItem(group, 2, "orange", "Orange");
                                RenderItem(group, 5, "lime", "Lime");
                                RenderItem(group, 8, "strawberry", "Strawberry");
                            }));
                            viewport.CloseComponent();
                        }));
                        selectContent.CloseComponent();

                        if (includeScrollButtons)
                        {
                            selectContent.OpenComponent<BradixSelectScrollDownButton>(2);
                            selectContent.AddAttribute(3, nameof(BradixSelectScrollDownButton.ChildContent), (RenderFragment)(button => button.AddContent(0, "Down")));
                            selectContent.CloseComponent();
                        }
                    }));
                    portal.CloseComponent();
                }));
                content.CloseComponent();
            }));
            builder.CloseComponent();
        };
    }

    private static void RenderItem(RenderTreeBuilder builder, int sequence, string value, string text)
    {
        builder.OpenComponent<BradixSelectItem>(sequence);
        builder.AddAttribute(sequence + 1, nameof(BradixSelectItem.Value), value);
        builder.AddAttribute(sequence + 2, nameof(BradixSelectItem.TextValue), text);
        builder.AddAttribute(sequence + 3, nameof(BradixSelectItem.ChildContent), (RenderFragment)(item =>
        {
            item.OpenComponent<BradixSelectItemText>(0);
            item.AddAttribute(1, nameof(BradixSelectItemText.ChildContent), (RenderFragment)(textContent => textContent.AddContent(0, text)));
            item.CloseComponent();
            item.OpenComponent<BradixSelectItemIndicator>(2);
            item.AddAttribute(3, nameof(BradixSelectItemIndicator.ChildContent), (RenderFragment)(indicator => indicator.AddContent(0, "[x]")));
            item.CloseComponent();
        }));
        builder.CloseComponent();
    }
}


public sealed partial class FocusCountingSelect : BradixSelect
{
    public int CompletedRenders { get; private set; }
    protected override Task OnAfterRenderAsync(bool firstRender)
    {
        CompletedRenders++;
        return base.OnAfterRenderAsync(firstRender);
    }

}
