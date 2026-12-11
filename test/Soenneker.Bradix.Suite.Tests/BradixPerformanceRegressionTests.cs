using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using System.Threading;

namespace Soenneker.Bradix.Suite.Tests;

public sealed class BradixPerformanceRegressionTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;
    public BradixPerformanceRegressionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _module = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix.js");
        _module.Mode = JSRuntimeMode.Loose;
        Services.AddBradixTestInterops();
    }

    [Test]
    public async Task Optional_attributes_size_only_live_entries_and_forward_case_insensitively(CancellationToken cancellationToken)
    {
        var probe = new BradixAttributeProbe();
        var empty = probe.BuildOptional(null);
        var populated = probe.BuildOptional("button");
        await Assert.That(empty.EnsureCapacity(0)).IsEqualTo(0);
        await Assert.That(populated.EnsureCapacity(0)).IsEqualTo(new Dictionary<string, object>(1).EnsureCapacity(0));
        for (int i = 0; i < 100; i++) probe.BuildOptional("button");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) probe.BuildOptional("button");
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        await Assert.That(allocated).IsEqualTo(0L);

        probe.Configure(additionalAttributes: new Dictionary<string, object> { ["ARIA-expanded"] = "false" });
        var forwarded = probe.Forward();
        forwarded["aria-expanded"] = "true";
        await Assert.That(forwarded.Count).IsEqualTo(1);
        await Assert.That(forwarded["ARIA-expanded"]).IsEqualTo("true");
    }

    [Test]
    public async Task Attribute_buffers_preserve_previous_render_and_observe_mutation(CancellationToken cancellationToken)
    {
        var additionalClass = new MutableAttributeText("first");
        var additional = new Dictionary<string, object> { ["CLASS"] = additionalClass, ["role"] = "link" };
        var probe = new BradixAttributeProbe();
        probe.Configure("control", "base", "color:red", additional);
        Dictionary<string, object> first = probe.BuildPopulated();
        additionalClass.Value = "second";
        additional.Remove("role");
        Dictionary<string, object> second = probe.BuildPopulated();
        await Assert.That(ReferenceEquals(first, second)).IsFalse();
        await Assert.That(first["class"]).IsEqualTo("base first");
        await Assert.That(first["role"]).IsEqualTo("link");
        await Assert.That(second["CLASS"]).IsEqualTo("base second");
        await Assert.That(second["role"]).IsEqualTo("button");
        await Assert.That(second["id"]).IsEqualTo("control");

        probe.Configure(cssClass: " ");
        Dictionary<string, object> empty = probe.BuildEmpty();
        await Assert.That(ReferenceEquals(first, empty)).IsTrue();
        await Assert.That(empty.Count).IsEqualTo(0);
        await Assert.That(second["class"]).IsEqualTo("base second");
    }

    [Test]
    public async Task Forwarding_wrappers_reuse_fragments_and_observe_replacement(CancellationToken cancellationToken)
    {
        RenderFragment first = builder => builder.AddContent(0, "first");
        RenderFragment second = builder => builder.AddContent(0, "second");
        var cut = Render<BradixDropdownMenuLabel>(p => p.Add(c => c.ChildContent, first));
        await Assert.That(ReferenceEquals(cut.FindComponent<BradixMenuLabel>().Instance.ChildContent, first)).IsTrue();
        cut.Render(p => p.Add(c => c.ChildContent, second));
        await Assert.That(ReferenceEquals(cut.FindComponent<BradixMenuLabel>().Instance.ChildContent, second)).IsTrue();
        await Assert.That(cut.Markup).Contains("second");
        await Assert.That(cut.Markup).DoesNotContain("first");
    }

    [Test]
    public async Task Forwarding_wrappers_preserve_empty_content_instead_of_enabling_defaults(CancellationToken cancellationToken)
    {
        var cut = Render<BradixDropdownMenuArrow>();
        BradixPopperArrow arrow = cut.FindComponent<BradixPopperArrow>().Instance;
        await Assert.That(arrow.ChildContent).IsNotNull();
        await Assert.That(cut.FindAll("svg").Count).IsEqualTo(0);
        RenderFragment? content = arrow.ChildContent;
        cut.Render();
        await Assert.That(ReferenceEquals(arrow.ChildContent, content)).IsTrue();
    }

    [Test]
    public async Task Slot_observes_mutated_attribute_text_and_preserves_whitespace_order(CancellationToken cancellationToken)
    {
        var text = new MutableAttributeText(" child ");
        var style = new MutableAttributeText(" color:red;; ");
        var attributes = new Dictionary<string, object> { ["class"] = text, ["style"] = style };
        var cut = Render<BradixSlot>(p => p.Add(c => c.ElementName, "div").Add(c => c.Class, "parent")
            .Add(c => c.Style, "display:block").Add(c => c.ChildAttributes, attributes));
        await Assert.That(cut.Find("div").GetAttribute("class")).IsEqualTo("parent  child ");
        await Assert.That(cut.Find("div").GetAttribute("style")).IsEqualTo("display:block; color:red;");
        text.Value = "next"; style.Value = "color:blue";
        cut.Render(p => p.Add(c => c.ChildAttributes, attributes));
        await Assert.That(cut.Find("div").GetAttribute("class")).IsEqualTo("parent next");
        await Assert.That(cut.Find("div").GetAttribute("style")).IsEqualTo("display:block; color:blue;");
    }

    [Test]
    public async Task Toast_hotkey_snapshot_detects_in_place_mutation_and_joined_key_collisions(CancellationToken cancellationToken)
    {
        var keys = new List<string> { "Alt", "F8" };
        var cut = Render<BradixToastViewport>(p => p.Add(c => c.Hotkey, keys));
        int initial = _module.Invocations.Count(c => c.Identifier == "registerToastViewport");
        keys.Clear(); keys.Add("Alt|F8");
        cut.Render(p => p.Add(c => c.Hotkey, keys));
        await Assert.That(_module.Invocations.Count(c => c.Identifier == "registerToastViewport")).IsEqualTo(initial + 1);
        var serialized = (JsonElement)_module.Invocations.Last(c => c.Identifier == "registerToastViewport").Arguments[4]!;
        await Assert.That(serialized.GetArrayLength()).IsEqualTo(1);
        await Assert.That(serialized[0].GetString()).IsEqualTo("Alt|F8");
        cut.Render(p => p.Add(c => c.Hotkey, keys));
        await Assert.That(_module.Invocations.Count(c => c.Identifier == "registerToastViewport")).IsEqualTo(initial + 1);
    }

    [Test]
    public async Task Popper_observes_in_place_collision_boundary_changes(CancellationToken cancellationToken)
    {
        var selectors = new List<string> { "#first", "#second" };
        var cut = Render<BradixPopper>(p => p.AddChildContent(builder =>
        {
            builder.OpenComponent<BradixPopperAnchor>(0); builder.CloseComponent();
            builder.OpenComponent<BradixPopperContent>(1);
            builder.AddAttribute(2, nameof(BradixPopperContent.CollisionBoundarySelectors), selectors);
            builder.CloseComponent();
        }));
        selectors[1] = "#changed";
        cut.FindComponent<BradixPopperContent>().Render(p => p.Add(c => c.CollisionBoundarySelectors, selectors));
        var invocation = _module.Invocations.Last(c => c.Identifier is "registerPopperContent" or "updatePopperContent");
        var options = (JsonElement)invocation.Arguments[invocation.Identifier == "registerPopperContent" ? 4 : 2]!;
        await Assert.That(options.GetProperty("collisionBoundarySelectors")[1].GetString()).IsEqualTo("#changed");
    }

    [Test]
    public async Task Slider_respects_fractional_minimum_and_decimal_gaps(CancellationToken cancellationToken)
    {
        var callbacks = new List<IReadOnlyList<double>>();
        var cut = Render<BradixSlider>(p => p.Add(c => c.Min, .05).Add(c => c.Max, 1.05)
            .Add(c => c.Step, .1).Add(c => c.ValuesChanged, values => callbacks.Add(values)));
        await cut.InvokeAsync(() => cut.Instance.HandlePointerStart(.2, 0, -1));
        await Assert.That(callbacks.Single()[0]).IsEqualTo(.25);

        var range = Render<BradixSlider>(p => p.Add(c => c.DefaultValues, new double[] { .1, .3 })
            .Add(c => c.Max, 1).Add(c => c.Step, .1).Add(c => c.MinStepsBetweenThumbs, 1)
            .Add(c => c.ValuesChanged, values => callbacks.Add(values)));
        await range.InvokeAsync(() => range.Instance.HandlePointerStart(.1, 0, 0));
        await range.InvokeAsync(() => range.Instance.HandlePointerMove(.2, 0));
        await range.InvokeAsync(() => range.Instance.HandlePointerMove(.3, 0));
        await Assert.That(callbacks.Count).IsEqualTo(2);
        await Assert.That(callbacks[1][0]).IsEqualTo(.2);
    }

    [Test]
    public async Task Slider_cancel_keeps_restored_state_private(CancellationToken cancellationToken)
    {
        var callbacks = new List<IReadOnlyList<double>>();
        var cut = Render<BradixSlider>(p => p.Add(c => c.DefaultValues, new double[] { 10 })
            .Add(c => c.ValuesChanged, values => callbacks.Add(values)));
        await cut.InvokeAsync(() => cut.Instance.HandlePointerStart(.2, 0, -1));
        await cut.InvokeAsync(cut.Instance.HandlePointerCancel);
        await Assert.That(callbacks[1][0]).IsEqualTo(10);
        ((double[])callbacks[1])[0] = 99;
        await cut.InvokeAsync(() => cut.Instance.HandlePointerStart(.1, 0, -1));
        await Assert.That(callbacks.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Slider_owns_callback_snapshots_and_suppresses_noop_and_rejected_moves(CancellationToken cancellationToken)
    {
        var callbacks = new List<IReadOnlyList<double>>();
        var cut = Render<BradixSlider>(p => p.Add(c => c.DefaultValues, new double[] { 10, 70 })
            .Add(c => c.MinStepsBetweenThumbs, 10).Add(c => c.ValuesChanged, values => callbacks.Add(values)));
        await cut.InvokeAsync(() => cut.Instance.HandlePointerStart(.1, 0, 0));
        await cut.InvokeAsync(() => cut.Instance.HandlePointerMove(.69, 0));
        await Assert.That(callbacks.Count).IsEqualTo(0);
        await cut.InvokeAsync(() => cut.Instance.HandlePointerMove(.2, 0));
        await cut.InvokeAsync(() => cut.Instance.HandlePointerMove(.3, 0));
        await Assert.That(callbacks[0][0]).IsEqualTo(20);
        await Assert.That(callbacks[1][0]).IsEqualTo(30);
        ((double[])callbacks[0])[0] = 99;
        await cut.InvokeAsync(() => cut.Instance.HandlePointerMove(.4, 0));
        await Assert.That(callbacks[2][0]).IsEqualTo(40);
        await Assert.That(callbacks[1][0]).IsEqualTo(30);
    }

    [Test]
    public async Task Slider_buffer_paths_match_existing_sort_gap_and_equality_semantics(CancellationToken cancellationToken)
    {
        MethodInfo method = typeof(BradixSlider).GetMethod("BuildChangedValues", BindingFlags.Static | BindingFlags.NonPublic)!;
        Type math = typeof(BradixSlider).Assembly.GetType("Soenneker.Bradix.BradixSliderMath")!;
        MethodInfo sort = math.GetMethod("GetNextSortedValues")!;
        MethodInfo gapCheck = math.GetMethod("HasMinStepsBetweenValues")!;
        var random = new Random(410);
        foreach (int count in new[] { 1, 2, 8, 64, 65, 100 })
        foreach (double gap in new[] { 0d, 1d, double.NaN })
        foreach (double value in new[] { 0d, -0d, 5d, double.NaN, double.PositiveInfinity })
        {
            double[] current = Enumerable.Range(0, count).Select(_ => (double)random.Next(0, 10)).ToArray();
            if (count > 1) current[0] = double.NaN;
            int index = count / 2;
            var expected = (List<double>)sort.Invoke(null, [current, value, index])!;
            bool changed = expected.Where((item, i) => item != current[i]).Any();
            bool valid = (bool)gapCheck.Invoke(null, [expected, gap])!;
            object?[] arguments = [current, value, index, gap, 0];
            var actual = (double[]?)method.Invoke(null, arguments);
            await Assert.That(actual is null).IsEqualTo(!changed || !valid);
            if (actual is not null)
            {
                await Assert.That(actual.SequenceEqual(expected)).IsTrue();
                await Assert.That((int)arguments[4]!).IsEqualTo(expected.IndexOf(value));
            }
        }
    }
}
