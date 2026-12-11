using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using System.Threading;

namespace Soenneker.Bradix.Suite.Tests;

public sealed class BradixSlotRenderTests : BunitContext
{
    [Test]
    public async ValueTask Slot_preserves_parent_handlers_with_optional_and_derived_child_events(CancellationToken cancellationToken)
    {
        List<string> calls = [];
        var slot = new Dictionary<string, object>
        {
            ["onclick"] = (Action)(() => calls.Add("click")),
            ["onpointerdown"] = EventCallback.Factory.Create<MouseEventArgs>(this, e => calls.Add(e.GetType().Name))
        };
        var child = new Dictionary<string, object>
        {
            ["onclick"] = null!,
            ["onpointerdown"] = (Action<PointerEventArgs>)(_ => calls.Add("child"))
        };
        var cut = Render<BradixSlot>(p => p.Add(c => c.ElementName, "button")
            .Add(c => c.AdditionalAttributes, slot).Add(c => c.ChildAttributes, child));
        await cut.Find("button").ClickAsync();
        await cut.Find("button").TriggerEventAsync("onpointerdown", new PointerEventArgs());
        await Assert.That(string.Join(",", calls)).IsEqualTo("click,child,PointerEventArgs");
    }

    [Test]
    public async ValueTask Slot_in_flight_composition_keeps_its_handler_pair_when_parameters_change(CancellationToken cancellationToken)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        List<string> calls = [];
        var child = new Dictionary<string, object> { ["onclick"] = (Func<Task>)(async () =>
        {
            calls.Add("old-child");
            await gate.Task;
        }) };
        var slot = new Dictionary<string, object> { ["onclick"] = (Action)(() => calls.Add("old-slot")) };
        var cut = Render<BradixSlot>(p => p.Add(c => c.ElementName, "button")
            .Add(c => c.AdditionalAttributes, slot).Add(c => c.ChildAttributes, child));
        var click = cut.Find("button").ClickAsync();
        child["onclick"] = (Action)(() => calls.Add("new-child"));
        slot["onclick"] = (Action)(() => calls.Add("new-slot"));
        cut.Render(p => p.Add(c => c.AdditionalAttributes, slot).Add(c => c.ChildAttributes, child));
        gate.SetResult();
        await click;
        await cut.Find("button").ClickAsync();
        await Assert.That(string.Join(",", calls)).IsEqualTo("old-child,old-slot,new-child,new-slot");

        slot.Remove("onclick");
        cut.Render(p => p.Add(c => c.AdditionalAttributes, slot));
        await cut.Find("button").ClickAsync();
        await Assert.That(string.Join(",", calls)).IsEqualTo("old-child,old-slot,new-child,new-slot,new-child");
    }

    [Test]
    [Arguments(" color:red ", " display:block;; ", "color:red; display:block;")]
    [Arguments("color:red;", "display:block;", "color:red; display:block;")]
    [Arguments(";;;", " display:block ", "; display:block;")]
    [Arguments("color:red", "  ", "color:red;")]
    public async ValueTask Slot_normalizes_styles_without_changing_declaration_order(string slotStyle, string childStyle, string expected, CancellationToken cancellationToken)
    {
        var cut = Render<BradixSlot>(p => p
            .Add(c => c.ElementName, "div")
            .Add(c => c.Style, slotStyle)
            .Add(c => c.ChildAttributes, new Dictionary<string, object> { ["style"] = childStyle }));
        await Assert.That(cut.Find("div").GetAttribute("style")).IsEqualTo(expected);
    }

    [Test]
    public async ValueTask Slot_attribute_count_changes_preserve_child_component_identity(CancellationToken cancellationToken)
    {
        RenderFragment child = builder =>
        {
            builder.OpenComponent<SlotStateProbe>(0);
            builder.CloseComponent();
        };
        var cut = Render<BradixSlot>(p => p
            .Add(c => c.ElementName, "div")
            .Add(c => c.ChildContent, child));
        var original = cut.FindComponent<SlotStateProbe>().Instance;

        cut.Render(p => p.Add(c => c.ChildAttributes, new Dictionary<string, object>
        {
            ["data-first"] = "one",
            ["data-second"] = "two"
        }));
        await Assert.That(ReferenceEquals(original, cut.FindComponent<SlotStateProbe>().Instance)).IsTrue();

        cut.Render(p => p.Add(c => c.ChildAttributes, (IReadOnlyDictionary<string, object>?)null));
        await Assert.That(ReferenceEquals(original, cut.FindComponent<SlotStateProbe>().Instance)).IsTrue();
        await Assert.That(cut.Find("div").HasAttribute("data-first")).IsFalse();
    }

    [Test]
    public async ValueTask Slot_merges_class_style_and_child_attribute_precedence(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixSlot>(0);
            builder.AddAttribute(1, nameof(BradixSlot.ElementName), "button");
            builder.AddAttribute(2, nameof(BradixSlot.Class), "slot-root");
            builder.AddAttribute(3, nameof(BradixSlot.Style), "color: steelblue; border: 1px solid currentColor;");
            builder.AddAttribute(4, nameof(BradixSlot.ChildAttributes), new Dictionary<string, object>
            {
                ["class"] = "child-root",
                ["style"] = "color: rebeccapurple; background: transparent;",
                ["type"] = "button",
                ["title"] = "child title"
            });
            builder.AddAttribute(5, nameof(BradixSlot.ChildContent), (RenderFragment)(contentBuilder =>
            {
                contentBuilder.AddContent(0, "Hello");
            }));
            builder.CloseComponent();
        });

        IElement button = cut.Find("button");
        string style = button.GetAttribute("style") ?? string.Empty;

        await Assert.That(button.ClassName).Contains("slot-root");
        await Assert.That(button.ClassName).Contains("child-root");
        await Assert.That(style).Contains("color: steelblue;");
        await Assert.That(style).Contains("color: rebeccapurple;");
        await Assert.That(button.GetAttribute("type")).IsEqualTo("button");
        await Assert.That(button.GetAttribute("title")).IsEqualTo("child title");
        await Assert.That(button.TextContent).IsEqualTo("Hello");
    }

    [Test]
    public async ValueTask Slot_composes_child_and_slot_click_handlers_in_child_first_order(CancellationToken cancellationToken)
    {
        List<string> calls = [];

        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixSlot>(0);
            builder.AddAttribute(1, nameof(BradixSlot.ElementName), "button");
            builder.AddAttribute(2, nameof(BradixSlot.AdditionalAttributes), new Dictionary<string, object>
            {
                ["onclick"] = (Action)(() =>
                {
                    calls.Add("slot");
                })
            });
            builder.AddAttribute(3, nameof(BradixSlot.ChildAttributes), new Dictionary<string, object>
            {
                ["onclick"] = (Action)(() =>
                {
                    calls.Add("child");
                }),
                ["type"] = "button"
            });
            builder.AddAttribute(4, nameof(BradixSlot.ChildContent), (RenderFragment)(contentBuilder =>
            {
                contentBuilder.AddContent(0, "Click");
            }));
            builder.CloseComponent();
        });

        await cut.Find("button").ClickAsync();

        await Assert.That(string.Join(",", calls)).IsEqualTo("child,slot");
    }

    [Test]
    public async ValueTask Slot_composes_typed_event_callbacks_in_child_first_order(CancellationToken cancellationToken)
    {
        List<string> calls = [];
        var receiver = new object();

        EventCallback<MouseEventArgs> slotCallback = EventCallback.Factory.Create<MouseEventArgs>(receiver,
            (MouseEventArgs args) => calls.Add($"slot:{args.Detail}"));
        EventCallback<MouseEventArgs> childCallback = EventCallback.Factory.Create<MouseEventArgs>(receiver,
            (MouseEventArgs args) => calls.Add($"child:{args.Detail}"));

        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixSlot>(0);
            builder.AddAttribute(1, nameof(BradixSlot.ElementName), "button");
            builder.AddAttribute(2, nameof(BradixSlot.AdditionalAttributes), new Dictionary<string, object>
            {
                ["onclick"] = slotCallback
            });
            builder.AddAttribute(3, nameof(BradixSlot.ChildAttributes), new Dictionary<string, object>
            {
                ["onclick"] = childCallback
            });
            builder.CloseComponent();
        });

        await cut.Find("button").ClickAsync(new MouseEventArgs { Detail = 2 });

        await Assert.That(string.Join(",", calls)).IsEqualTo("child:2,slot:2");
    }

    [Test]
    public async ValueTask Slot_composes_wrapped_custom_event_callbacks_without_reflection(CancellationToken cancellationToken)
    {
        List<string> calls = [];
        var slotCallback = BradixEventCallback.Create<CustomEventArgs>(args => calls.Add($"slot:{args.Value}"));
        var childCallback = BradixEventCallback.Create<CustomEventArgs>(args => calls.Add($"child:{args.Value}"));

        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixSlot>(0);
            builder.AddAttribute(1, nameof(BradixSlot.ElementName), "button");
            builder.AddAttribute(2, nameof(BradixSlot.AdditionalAttributes), new Dictionary<string, object>
            {
                ["oncustom"] = slotCallback
            });
            builder.AddAttribute(3, nameof(BradixSlot.ChildAttributes), new Dictionary<string, object>
            {
                ["oncustom"] = childCallback
            });
            builder.CloseComponent();
        });

        await cut.Find("button").TriggerEventAsync("oncustom", new CustomEventArgs { Value = 42 });

        await Assert.That(string.Join(",", calls)).IsEqualTo("child:42,slot:42");
    }

    [Test]
    public async ValueTask Slot_requires_non_empty_element_name(CancellationToken cancellationToken)
    {
        await Assert.That(() => Render(builder =>
        {
            builder.OpenComponent<BradixSlot>(0);
            builder.AddAttribute(1, nameof(BradixSlot.ElementName), "");
            builder.CloseComponent();
        })).Throws<InvalidOperationException>();
    }

    private sealed class CustomEventArgs : EventArgs
    {
        public int Value { get; init; }
    }
}

public sealed class SlotStateProbe : ComponentBase
{
    protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
    {
        builder.AddContent(0, "Preserved child");
    }
}
