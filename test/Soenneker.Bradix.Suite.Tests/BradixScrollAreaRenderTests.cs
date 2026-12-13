using System;
using System.Threading;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Soenneker.Bradix.Suite.Tests;

[NotInParallel]
public sealed class BradixScrollAreaRenderTests : BunitContext
{
    public BradixScrollAreaRenderTests()
    {
        BunitJSModuleInterop module = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix.js");
        module.SetupVoid("registerScrollAreaRoot", _ => true).SetVoidResult();
        module.SetupVoid("unregisterScrollAreaRoot", _ => true).SetVoidResult();
        module.SetupVoid("registerScrollAreaViewport", _ => true).SetVoidResult();
        module.SetupVoid("unregisterScrollAreaViewport", _ => true).SetVoidResult();
        module.SetupVoid("registerScrollAreaScrollbar", _ => true).SetVoidResult();
        module.SetupVoid("unregisterScrollAreaScrollbar", _ => true).SetVoidResult();

        Services.AddBradixTestInterops();
    }

    [Test]
    public async ValueTask Position_only_changes_keep_the_scroll_area_subtree_mounted_without_rendering()
    {
        var cut = Render(CreateScrollArea(type: ScrollAreaType.Always));
        var root = cut.FindComponent<BradixScrollArea>();
        await root.Instance.HandleViewportMetricsChanged(0, 0, 500, 500, 100, 100);
        int initial = root.RenderCount;
        for (int i = 1; i <= 100; i++)
            await root.Instance.HandleViewportMetricsChanged(i, i, 500, 500, 100, 100);
        await Assert.That(root.RenderCount).IsEqualTo(initial);
        await root.Instance.HandleViewportMetricsChanged(100, 100, 600, 500, 100, 100);
        await Assert.That(root.RenderCount).IsGreaterThan(initial);
    }

    [Test]
    public async ValueTask Changing_scrollbar_orientation_releases_previous_axis(CancellationToken cancellationToken)
    {
        var cut = Render<BradixScrollArea>(p => p.Add(c => c.Type, ScrollAreaType.Always).AddChildContent(builder =>
        {
            builder.OpenComponent<BradixScrollAreaViewport>(0);
            builder.CloseComponent();
            builder.OpenComponent<BradixScrollAreaScrollbar>(1);
            builder.CloseComponent();
        }));
        var scrollbar = cut.FindComponent<BradixScrollAreaScrollbar>();
        scrollbar.Render(p => p.Add(c => c.Orientation, Orientation.Horizontal));

        string? style = cut.Find("[data-radix-scroll-area-viewport]").GetAttribute("style");
        await Assert.That(style).Contains("overflow-x: scroll");
        await Assert.That(style).Contains("overflow-y: hidden");
    }

    [Test]
    public async ValueTask Always_scroll_area_renders_scrollbar_parts(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateScrollArea(type: ScrollAreaType.Always, includeHorizontal: true));

        await Assert.That(cut.FindAll("[data-orientation]").Count).IsEqualTo(2);
        await Assert.That(cut.Markup).DoesNotContain("data-bradix-scroll-area-thumb");
    }

    [Test]
    public async ValueTask Auto_scroll_area_mounts_scrollbar_when_overflow_detected(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateScrollArea(type: ScrollAreaType.Auto));
        IRenderedComponent<BradixScrollArea> root = cut.FindComponent<BradixScrollArea>();

        await Assert.That(cut.FindAll("[data-state='visible']")).IsEmpty();

        await root.Instance.HandleViewportMetricsChanged(0, 0, 500, 500, 100, 100);

        await Assert.That(cut.FindAll("[data-state='visible']")).IsNotEmpty();
    }

    [Test]
    public async ValueTask Auto_scroll_area_keeps_viewport_scrollable_when_scrollbar_part_is_mounted(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateScrollArea(type: ScrollAreaType.Auto));

        IElement viewport = cut.Find("[data-radix-scroll-area-viewport]");

        await Assert.That(viewport.GetAttribute("style")).Contains("overflow-x: hidden");
        await Assert.That(viewport.GetAttribute("style")).Contains("overflow-y: scroll");
    }

    [Test]
    public async ValueTask Hover_scroll_area_shows_scrollbar_on_hover(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateScrollArea(type: ScrollAreaType.Hover));
        IRenderedComponent<BradixScrollArea> root = cut.FindComponent<BradixScrollArea>();

        await root.Instance.HandleViewportMetricsChanged(0, 0, 500, 500, 100, 100);
        await Assert.That(cut.FindAll("[data-state='visible']")).IsEmpty();

        await root.Instance.HandleHoverChanged(true);
        await Assert.That(cut.FindAll("[data-state='visible']")).IsNotEmpty();
    }

    [Test]
    public async ValueTask Hover_scroll_area_hides_after_scroll_hide_delay_on_pointer_leave(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateScrollArea(type: ScrollAreaType.Hover, scrollHideDelay: 10));
        IRenderedComponent<BradixScrollArea> root = cut.FindComponent<BradixScrollArea>();

        await root.Instance.HandleViewportMetricsChanged(0, 0, 500, 500, 100, 100);
        await root.Instance.HandleHoverChanged(true);

        await Assert.That(cut.FindAll("[data-state='visible']")).IsNotEmpty();

        await root.Instance.HandleHoverChanged(false);
        await Assert.That(cut.FindAll("[data-state='visible']")).IsNotEmpty();

        await Task.Delay(40, cancellationToken);
        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.FindAll("[data-state='visible']")).IsEmpty();
        }, TimeSpan.FromSeconds(2));
    }

    [Test]
    public async ValueTask Scroll_type_hides_after_scroll_end_and_scroll_hide_delay(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateScrollArea(type: ScrollAreaType.Scroll, scrollHideDelay: 20));
        IRenderedComponent<BradixScrollArea> root = cut.FindComponent<BradixScrollArea>();

        await root.Instance.HandleViewportMetricsChanged(0, 40, 500, 500, 100, 100);

        await Assert.That(cut.FindAll("[data-state='visible']")).IsNotEmpty();

        await Task.Delay(160, cancellationToken);

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.FindAll("[data-state='visible']")).IsEmpty();
        }, TimeSpan.FromSeconds(2));
    }

    [Test]
    public async ValueTask Scroll_type_keeps_scrollbar_visible_while_pointer_is_over_it(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(CreateScrollArea(type: ScrollAreaType.Scroll, scrollHideDelay: 20));
        IRenderedComponent<BradixScrollArea> root = cut.FindComponent<BradixScrollArea>();

        await root.Instance.HandleViewportMetricsChanged(0, 40, 500, 500, 100, 100);
        await Assert.That(cut.FindAll("[data-state='visible']")).IsNotEmpty();

        await root.Instance.HandleScrollbarPointerChanged("vertical", true);

        await Task.Delay(160, cancellationToken);

        await Assert.That(cut.FindAll("[data-state='visible']")).IsNotEmpty();

        await root.Instance.HandleScrollbarPointerChanged("vertical", false);
        await Task.Delay(40, cancellationToken);

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.FindAll("[data-state='visible']")).IsEmpty();
        }, TimeSpan.FromSeconds(2));
    }

    [Test]
    public async ValueTask Corner_renders_when_both_scrollbars_visible(CancellationToken cancellationToken)
    {
        bool showCorner = true;
        IRenderedComponent<ContainerFragment> cut = Render(CreateScrollArea(ScrollAreaType.Always, includeHorizontal: true, showCorner: () => showCorner));
        IRenderedComponent<BradixScrollArea> root = cut.FindComponent<BradixScrollArea>();

        await root.Instance.HandleViewportMetricsChanged(0, 0, 500, 500, 100, 100);
        await root.Instance.HandleScrollbarMetricsChanged("horizontal", 100, 9, 0, 0);
        await root.Instance.HandleScrollbarMetricsChanged("vertical", 12, 100, 0, 0);

        async Task AssertCornerGeometry(string width, string height)
        {
            string? style = cut.Find("[dir]").GetAttribute("style");
            await Assert.That(style).Contains($"--radix-scroll-area-corner-width: {width}px");
            await Assert.That(style).Contains($"--radix-scroll-area-corner-height: {height}px");
            await Assert.That(cut.FindAll(".scrollbar").Count).IsEqualTo(2);
        }

        await Assert.That(cut.FindAll(".corner")).HasSingleItem();
        await AssertCornerGeometry("12", "9");

        showCorner = false;
        root.Render();
        await Assert.That(cut.FindAll(".corner")).IsEmpty();
        await AssertCornerGeometry("0", "0");

        showCorner = true;
        root.Render();
        await Assert.That(cut.FindAll(".corner")).HasSingleItem();
        await AssertCornerGeometry("12", "9");
    }

    [Test]
    public async ValueTask Inherited_direction_sets_root_dir(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixDirectionProvider>(0);
            builder.AddAttribute(1, nameof(BradixDirectionProvider.Dir), "rtl");
            builder.AddAttribute(2, nameof(BradixDirectionProvider.ChildContent), (RenderFragment)(contentBuilder =>
            {
                CreateScrollArea(type: ScrollAreaType.Always)(contentBuilder);
            }));
            builder.CloseComponent();
        });

        IRenderedComponent<BradixScrollArea> root = cut.FindComponent<BradixScrollArea>();
        await root.Instance.HandleViewportMetricsChanged(0, 0, 500, 500, 100, 100);

        await Assert.That(cut.Find(".root").GetAttribute("dir")).IsEqualTo("rtl");
    }

    [Test]
    public async ValueTask Viewport_forwards_nonce_to_injected_style_tag(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixScrollArea>(0);
            builder.AddAttribute(1, nameof(BradixScrollArea.ChildContent), (RenderFragment)(contentBuilder =>
            {
                contentBuilder.OpenComponent<BradixScrollAreaViewport>(0);
                contentBuilder.AddAttribute(1, nameof(BradixScrollAreaViewport.Nonce), "csp-nonce");
                contentBuilder.CloseComponent();
            }));
            builder.CloseComponent();
        });

        await Assert.That(cut.Find("style").GetAttribute("nonce")).IsEqualTo("csp-nonce");
    }

    private static RenderFragment CreateScrollArea(ScrollAreaType type, bool includeHorizontal = false, Func<bool>? showCorner = null, int? scrollHideDelay = null)
    {
        return builder =>
        {
            builder.OpenComponent<BradixScrollArea>(0);
            builder.AddAttribute(1, nameof(BradixScrollArea.Type), (object) type);
            builder.AddAttribute(2, nameof(BradixScrollArea.Class), "root");
            if (scrollHideDelay.HasValue)
                builder.AddAttribute(4, nameof(BradixScrollArea.ScrollHideDelay), scrollHideDelay.Value);
            builder.AddAttribute(3, nameof(BradixScrollArea.ChildContent), (RenderFragment)(contentBuilder =>
            {
                contentBuilder.OpenComponent<BradixScrollAreaViewport>(0);
                contentBuilder.AddAttribute(1, nameof(BradixScrollAreaViewport.ChildContent), (RenderFragment)(viewportBuilder =>
                {
                    viewportBuilder.OpenElement(0, "div");
                    viewportBuilder.AddContent(1, "Content");
                    viewportBuilder.CloseElement();
                }));
                contentBuilder.CloseComponent();

                contentBuilder.OpenComponent<BradixScrollAreaScrollbar>(10);
                contentBuilder.AddAttribute(11, nameof(BradixScrollAreaScrollbar.Orientation), (object) Orientation.Vertical);
                contentBuilder.AddAttribute(12, nameof(BradixScrollAreaScrollbar.Class), "scrollbar");
                contentBuilder.AddAttribute(13, nameof(BradixScrollAreaScrollbar.ChildContent), (RenderFragment)(scrollbarBuilder =>
                {
                    scrollbarBuilder.OpenComponent<BradixScrollAreaThumb>(0);
                    scrollbarBuilder.AddAttribute(1, nameof(BradixScrollAreaThumb.Class), "thumb");
                    scrollbarBuilder.CloseComponent();
                }));
                contentBuilder.CloseComponent();

                if (includeHorizontal)
                {
                    contentBuilder.OpenComponent<BradixScrollAreaScrollbar>(20);
                    contentBuilder.AddAttribute(21, nameof(BradixScrollAreaScrollbar.Orientation), (object) Orientation.Horizontal);
                    contentBuilder.AddAttribute(22, nameof(BradixScrollAreaScrollbar.Class), "scrollbar");
                    contentBuilder.AddAttribute(23, nameof(BradixScrollAreaScrollbar.ChildContent), (RenderFragment)(scrollbarBuilder =>
                    {
                        scrollbarBuilder.OpenComponent<BradixScrollAreaThumb>(0);
                        scrollbarBuilder.AddAttribute(1, nameof(BradixScrollAreaThumb.Class), "thumb");
                        scrollbarBuilder.CloseComponent();
                    }));
                    contentBuilder.CloseComponent();
                }

                if (showCorner?.Invoke() == true)
                {
                    contentBuilder.OpenComponent<BradixScrollAreaCorner>(30);
                    contentBuilder.AddAttribute(31, nameof(BradixScrollAreaCorner.Class), "corner");
                    contentBuilder.CloseComponent();
                }
            }));
            builder.CloseComponent();
        };
    }
}
