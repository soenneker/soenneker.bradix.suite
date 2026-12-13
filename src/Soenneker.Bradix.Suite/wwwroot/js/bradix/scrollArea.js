const scrollAreaRootHandlers = new WeakMap();
const scrollAreaViewportHandlers = new WeakMap();
const scrollAreaScrollbarHandlers = new WeakMap();

function invokeDotNetSafe(dotNetRef, methodName, ...args) {
  dotNetRef.invokeMethodAsync(methodName, ...args).catch(() => {});
}

function invokeLatest(registration, isCurrent, dotNetRef, methodName, ...args) {
  registration.latest = args;
  if (registration.sending) return;
  registration.sending = true;
  const drain = async () => {
    try {
      while (registration.latest && isCurrent()) {
        const latest = registration.latest;
        registration.latest = null;
        await dotNetRef.invokeMethodAsync(methodName, ...latest);
      }
    } catch { registration.latest = null; }
    finally { registration.sending = false; }
  };
  void drain();
}

export function registerScrollAreaRoot(element, dotNetRef) {
  if (!element) {
    return;
  }

  unregisterScrollAreaRoot(element);

  const pointerenter = () => {
    invokeDotNetSafe(dotNetRef, "HandleHoverChanged", true);
  };

  const pointerleave = () => {
    invokeDotNetSafe(dotNetRef, "HandleHoverChanged", false);
  };

  element.addEventListener("pointerenter", pointerenter);
  element.addEventListener("pointerleave", pointerleave);
  scrollAreaRootHandlers.set(element, { pointerenter, pointerleave });
}

export function unregisterScrollAreaRoot(element) {
  const handlers = scrollAreaRootHandlers.get(element);

  if (!handlers) {
    return;
  }

  element.removeEventListener("pointerenter", handlers.pointerenter);
  element.removeEventListener("pointerleave", handlers.pointerleave);
  scrollAreaRootHandlers.delete(element);
}

export function registerScrollAreaViewport(viewport, content, dotNetRef) {
  if (!viewport) {
    return;
  }

  unregisterScrollAreaViewport(viewport);

  const registration = {
    animationFrameId: 0,
    metrics: null
  };

  const notify = () => {
    if (scrollAreaViewportHandlers.get(viewport) !== registration) {
      return;
    }

    const contentElement = content || viewport.firstElementChild;
    const scrollLeft = viewport.scrollLeft;
    const scrollTop = viewport.scrollTop;
    const scrollWidth = contentElement ? contentElement.scrollWidth : viewport.scrollWidth;
    const scrollHeight = contentElement ? contentElement.scrollHeight : viewport.scrollHeight;
    const width = viewport.offsetWidth;
    const height = viewport.offsetHeight;
    const previous = registration.metrics;
    if (previous && previous.scrollLeft === scrollLeft && previous.scrollTop === scrollTop &&
        previous.scrollWidth === scrollWidth && previous.scrollHeight === scrollHeight &&
        previous.width === width && previous.height === height) {
      return;
    }

    const metrics = previous || (registration.metrics = {});
    metrics.scrollLeft = scrollLeft;
    metrics.scrollTop = scrollTop;
    metrics.scrollWidth = scrollWidth;
    metrics.scrollHeight = scrollHeight;
    metrics.width = width;
    metrics.height = height;
    invokeLatest(
      registration, () => scrollAreaViewportHandlers.get(viewport) === registration, dotNetRef,
      "HandleViewportMetricsChanged",
      scrollLeft,
      scrollTop,
      scrollWidth,
      scrollHeight,
      width,
      height
    );
  };

  const runNotify = () => {
    registration.animationFrameId = 0;
    notify();
  };
  const queueNotify = () => {
    if (registration.animationFrameId || scrollAreaViewportHandlers.get(viewport) !== registration) {
      return;
    }
    registration.animationFrameId = requestAnimationFrame(runNotify);
  };

  const scroll = queueNotify;
  viewport.addEventListener("scroll", scroll);

  const resizeObserver = new ResizeObserver(queueNotify);
  resizeObserver.observe(viewport);
  if (content) resizeObserver.observe(content);

  registration.scroll = scroll;
  registration.resizeObserver = resizeObserver;
  scrollAreaViewportHandlers.set(viewport, registration);
  queueNotify();
}

export function unregisterScrollAreaViewport(viewport) {
  const handlers = scrollAreaViewportHandlers.get(viewport);

  if (!handlers) {
    return;
  }

  viewport.removeEventListener("scroll", handlers.scroll);
  handlers.resizeObserver.disconnect();

  if (handlers.animationFrameId) {
    cancelAnimationFrame(handlers.animationFrameId);
  }

  scrollAreaViewportHandlers.delete(viewport);
}

export function registerScrollAreaScrollbar(scrollbar, thumb, viewport, orientation, dir, dotNetRef) {
  if (!scrollbar || !viewport) {
    return;
  }

  unregisterScrollAreaScrollbar(scrollbar);
  const thumbElement = thumb instanceof HTMLElement ? thumb : null;
  const registration = { animationFrameId: 0, metrics: null, pointerup: null };

  const getPaddingValue = (style, property) => {
    const raw = style ? style[property] : "0";
    const value = Number.parseInt(raw || "0", 10);
    return Number.isFinite(value) ? value : 0;
  };

  const notify = () => {
    if (scrollAreaScrollbarHandlers.get(scrollbar) !== registration) {
      return;
    }

    const style = getComputedStyle(scrollbar);
    const paddingStart = orientation === "horizontal"
      ? getPaddingValue(style, "paddingLeft")
      : getPaddingValue(style, "paddingTop");
    const paddingEnd = orientation === "horizontal"
      ? getPaddingValue(style, "paddingRight")
      : getPaddingValue(style, "paddingBottom");

    const width = scrollbar.clientWidth;
    const height = scrollbar.clientHeight;
    // These variables belong to the browser; the thumb consumes them without
    // waiting for a circuit round trip. The scrollbar's structural style is stable.
    const horizontal = orientation === "horizontal";
    const viewportSize = horizontal ? viewport.offsetWidth : viewport.offsetHeight;
    const content = viewport.firstElementChild || viewport;
    const contentSize = horizontal ? content.scrollWidth : content.scrollHeight;
    const trackSize = (horizontal ? width : height) - paddingStart - paddingEnd;
    const thumbSize = Math.max(contentSize > 0 ? trackSize * viewportSize / contentSize : 0, 18);
    const range = Math.max(0, contentSize - viewportSize);
    const raw = horizontal ? viewport.scrollLeft : viewport.scrollTop;
    const position = horizontal && dir === "rtl" ? Math.min(0, Math.max(-range, raw)) + range : Math.min(range, Math.max(0, raw));
    const offset = range > 0 ? position / range * (trackSize - thumbSize) : 0;
    if (registration.thumbSize !== thumbSize || scrollbar.style.getPropertyValue?.("--bradix-scroll-thumb-size") === "") {
      registration.thumbSize = thumbSize;
      scrollbar.style.setProperty("--bradix-scroll-thumb-size", `${thumbSize}px`);
    }
    if (registration.thumbOffset !== offset || scrollbar.style.getPropertyValue?.("--bradix-scroll-thumb-offset") === "") {
      registration.thumbOffset = offset;
      scrollbar.style.setProperty("--bradix-scroll-thumb-offset", `${offset}px`);
    }
    const previous = registration.metrics;
    if (previous && previous.width === width && previous.height === height &&
        previous.paddingStart === paddingStart && previous.paddingEnd === paddingEnd) {
      return;
    }

    const metrics = previous || (registration.metrics = {});
    metrics.width = width;
    metrics.height = height;
    metrics.paddingStart = paddingStart;
    metrics.paddingEnd = paddingEnd;
    invokeLatest(registration, () => scrollAreaScrollbarHandlers.get(scrollbar) === registration, dotNetRef, "HandleScrollbarMetricsChanged", orientation, width, height, paddingStart, paddingEnd);
  };

  const runNotify = () => {
    registration.animationFrameId = 0;
    notify();
  };
  const queueNotify = () => {
    if (registration.animationFrameId || scrollAreaScrollbarHandlers.get(scrollbar) !== registration) {
      return;
    }
    registration.animationFrameId = requestAnimationFrame(runNotify);
  };

  const getThumbSize = () => {
    if (thumbElement) {
      return orientation === "horizontal" ? thumbElement.offsetWidth : thumbElement.offsetHeight;
    }

    return 0;
  };

  const getScrollPosition = (pointerPosition, pointerOffset) => {
    const style = getComputedStyle(scrollbar);
    const paddingStart = orientation === "horizontal"
      ? getPaddingValue(style, "paddingLeft")
      : getPaddingValue(style, "paddingTop");
    const paddingEnd = orientation === "horizontal"
      ? getPaddingValue(style, "paddingRight")
      : getPaddingValue(style, "paddingBottom");
    const thumbSize = getThumbSize();
    const scrollbarSize = orientation === "horizontal" ? scrollbar.clientWidth : scrollbar.clientHeight;
    const viewportSize = orientation === "horizontal" ? viewport.offsetWidth : viewport.offsetHeight;
    const contentSize = orientation === "horizontal" ? viewport.scrollWidth : viewport.scrollHeight;
    const maxScrollPos = contentSize - viewportSize;
    const thumbCenter = thumbSize / 2;
    const offset = pointerOffset || thumbCenter;
    const thumbOffsetFromEnd = thumbSize - offset;
    const minPointerPos = paddingStart + offset;
    const maxPointerPos = scrollbarSize - paddingEnd - thumbOffsetFromEnd;

    if (maxPointerPos <= minPointerPos || maxScrollPos <= 0) {
      return 0;
    }

    const ratio = (pointerPosition - minPointerPos) / (maxPointerPos - minPointerPos);
    const clamped = Math.min(1, Math.max(0, ratio));

    if (orientation === "horizontal" && dir === "rtl") {
      return -maxScrollPos + clamped * maxScrollPos;
    }

    return clamped * maxScrollPos;
  };

  const isScrollingWithinScrollbarBounds = (scrollPos, maxScrollPos) => {
    const offset = Math.abs(scrollPos);
    return offset > 0 && offset < maxScrollPos;
  };

  let activePointerOffset = 0;
  let activePointerId = null;
  let previousBodyWebkitUserSelect = "";
  let previousViewportScrollBehavior = "";
  const pointerdown = (event) => {
    if (event.button !== 0) {
      return;
    }

    registration.pointerup?.();
    event.preventDefault();

    const targetThumb = thumbElement &&
      event.target instanceof Node &&
      thumbElement.contains(event.target)
      ? thumbElement
      : null;

    if (targetThumb) {
      const thumbRect = targetThumb.getBoundingClientRect();
      activePointerOffset = orientation === "horizontal"
        ? event.clientX - thumbRect.left
        : event.clientY - thumbRect.top;
    } else {
      activePointerOffset = 0;
    }

    activePointerId = typeof event.pointerId === "number" ? event.pointerId : null;
    previousBodyWebkitUserSelect = document.body.style.webkitUserSelect || "";
    previousViewportScrollBehavior = viewport.style.scrollBehavior || "";
    document.body.style.webkitUserSelect = "none";
    viewport.style.scrollBehavior = "auto";

    if (activePointerId !== null && typeof scrollbar.setPointerCapture === "function") {
      try {
        scrollbar.setPointerCapture(activePointerId);
      } catch {
      }
    }

    const scrollbarRect = scrollbar.getBoundingClientRect();
    const pointerPosition = orientation === "horizontal"
      ? event.clientX - scrollbarRect.left
      : event.clientY - scrollbarRect.top;

    const nextScrollPosition = getScrollPosition(pointerPosition, activePointerOffset);

    if (orientation === "horizontal") {
      viewport.scrollLeft = nextScrollPosition;
    } else {
      viewport.scrollTop = nextScrollPosition;
    }

    const pointermove = (moveEvent) => {
      if (activePointerId !== null && moveEvent.pointerId !== activePointerId) {
        return;
      }

      const movePosition = orientation === "horizontal"
        ? moveEvent.clientX - scrollbarRect.left
        : moveEvent.clientY - scrollbarRect.top;
      const moveScrollPosition = getScrollPosition(movePosition, activePointerOffset);

      if (orientation === "horizontal") {
        viewport.scrollLeft = moveScrollPosition;
      } else {
        viewport.scrollTop = moveScrollPosition;
      }
    };

    const pointerup = (event) => {
      if (event && typeof event.pointerId === "number" && event.pointerId !== activePointerId) {
        return;
      }

      document.removeEventListener("pointermove", pointermove);
      document.removeEventListener("pointerup", pointerup);
      document.removeEventListener("pointercancel", pointerup);
      document.body.style.webkitUserSelect = previousBodyWebkitUserSelect;
      viewport.style.scrollBehavior = previousViewportScrollBehavior;

      if (activePointerId !== null &&
        typeof scrollbar.hasPointerCapture === "function" &&
        typeof scrollbar.releasePointerCapture === "function") {
        try {
          if (scrollbar.hasPointerCapture(activePointerId)) {
            scrollbar.releasePointerCapture(activePointerId);
          }
        } catch {
        }
      }

      activePointerId = null;
      registration.pointermove = null;
      registration.pointerup = null;
    };

    document.addEventListener("pointermove", pointermove);
    document.addEventListener("pointerup", pointerup);
    document.addEventListener("pointercancel", pointerup);

    const handlers = scrollAreaScrollbarHandlers.get(scrollbar);
    if (handlers) {
      handlers.pointermove = pointermove;
      handlers.pointerup = pointerup;
    }
  };

  const wheel = (event) => {
    const target = event.target;
    const isScrollbarWheel = target instanceof HTMLElement && scrollbar.contains(target);
    if (!isScrollbarWheel) {
      return;
    }

    const maxScrollPos = orientation === "horizontal"
      ? viewport.scrollWidth - viewport.offsetWidth
      : viewport.scrollHeight - viewport.offsetHeight;
    const delta = orientation === "horizontal"
      ? (Math.abs(event.deltaX) > Math.abs(event.deltaY) ? event.deltaX : event.deltaY)
      : event.deltaY;
    const nextScrollPos = orientation === "horizontal"
      ? viewport.scrollLeft + delta
      : viewport.scrollTop + delta;
    const range = Math.max(maxScrollPos, 0);
    const isRtl = orientation === "horizontal" && dir === "rtl";
    const clampedScrollPos = Math.min(Math.max(nextScrollPos, isRtl ? -range : 0), isRtl ? 0 : range);

    const previousScrollPos = orientation === "horizontal"
      ? viewport.scrollLeft
      : viewport.scrollTop;

    if (orientation === "horizontal") {
      viewport.scrollLeft = clampedScrollPos;
    } else {
      viewport.scrollTop = clampedScrollPos;
    }

    if (clampedScrollPos !== previousScrollPos || isScrollingWithinScrollbarBounds(clampedScrollPos, maxScrollPos)) {
      event.preventDefault();
    }
  };

  const resizeObserver = new ResizeObserver(queueNotify);
  resizeObserver.observe(scrollbar);
  resizeObserver.observe(viewport);
  if (viewport.firstElementChild) resizeObserver.observe(viewport.firstElementChild);
  if (thumbElement) {
    resizeObserver.observe(thumbElement);
  }

  scrollbar.addEventListener("pointerdown", pointerdown);
  scrollbar.addEventListener("wheel", wheel, { passive: false });
  viewport.addEventListener("scroll", queueNotify, { passive: true });
  Object.assign(registration, { pointerdown, pointermove: null, wheel, resizeObserver, viewport, scroll: queueNotify });
  scrollAreaScrollbarHandlers.set(scrollbar, registration);
  queueNotify();
}

export function unregisterScrollAreaScrollbar(scrollbar) {
  const handlers = scrollAreaScrollbarHandlers.get(scrollbar);

  if (!handlers) {
    return;
  }

  scrollbar.removeEventListener("pointerdown", handlers.pointerdown);
  handlers.viewport.removeEventListener("scroll", handlers.scroll);
  handlers.resizeObserver.disconnect();
  scrollbar.removeEventListener("wheel", handlers.wheel);
  if (handlers.animationFrameId) {
    cancelAnimationFrame(handlers.animationFrameId);
  }

  // Restore selection, scroll behavior and pointer capture on disposal during a drag.
  handlers.pointerup?.();

  scrollAreaScrollbarHandlers.delete(scrollbar);
}
