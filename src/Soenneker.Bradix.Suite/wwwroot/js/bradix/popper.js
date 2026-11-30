const popperContentHandlers = new WeakMap();

function getFloatingUi() {
  const floating = globalThis.FloatingUIDOM;

  if (!floating) {
    throw new Error("Floating UI has not been loaded. IFloatingUiInterop must initialize FloatingUIDOM before Popper registration.");
  }

  return floating;
}

function getSideAndAlign(placement) {
  const [side, align = "center"] = placement.split("-");
  return [side, align];
}

function getPlacement(options) {
  const side = options.side || "bottom";
  const align = options.align || "center";
  return align === "center" ? side : `${side}-${align}`;
}

function getCollisionPadding(options) {
  const padding = options.collisionPadding ?? 0;

  if (typeof padding === "number") {
    return padding;
  }

  return {
    top: 0,
    right: 0,
    bottom: 0,
    left: 0,
    ...padding
  };
}

function getCollisionBoundarySelectors(options) {
  const selectors = [];

  if (typeof options.collisionBoundarySelector === "string" && options.collisionBoundarySelector.trim()) {
    selectors.push(options.collisionBoundarySelector);
  }

  if (Array.isArray(options.collisionBoundarySelectors)) {
    for (const selector of options.collisionBoundarySelectors) {
      if (typeof selector === "string" && selector.trim()) {
        selectors.push(selector);
      }
    }
  }

  if (selectors.length < 2) return selectors;
  return [...new Set(selectors)];
}

function getCollisionBoundary(selectors) {
  const boundary = [];

  for (const selector of selectors) {
    for (const element of document.querySelectorAll(selector)) {
      boundary.push(element);
    }
  }

  return boundary;
}

function getImplicitCollisionBoundary(reference) {
  const contextElement = reference?.contextElement instanceof Element ? reference.contextElement : null;

  if (!contextElement) {
    return null;
  }

  let element = contextElement.parentElement;

  while (element && element !== document.body && element !== document.documentElement) {
    const style = globalThis.getComputedStyle?.(element);
    const overflow = `${style?.overflow || ""} ${style?.overflowX || ""} ${style?.overflowY || ""}`;

    if (/(auto|scroll|hidden|clip)/.test(overflow)) {
      return element;
    }

    element = element.parentElement;
  }

  return null;
}

function alignToOrigin(align) {
  return align === "start" ? "0%" : align === "end" ? "100%" : "50%";
}

function transformOriginMiddleware(arrowWidth, arrowHeight) {
  return {
    name: "transformOrigin",
    options: { arrowWidth, arrowHeight },
    fn(data) {
      const { placement, rects, middlewareData } = data;
      const cannotCenterArrow = middlewareData.arrow?.centerOffset !== 0;
      const isArrowHidden = cannotCenterArrow;
      const resolvedArrowWidth = isArrowHidden ? 0 : arrowWidth;
      const resolvedArrowHeight = isArrowHidden ? 0 : arrowHeight;
      const [placedSide, placedAlign] = getSideAndAlign(placement);
      const noArrowAlign = alignToOrigin(placedAlign);
      const arrowXCenter = (middlewareData.arrow?.x ?? 0) + resolvedArrowWidth / 2;
      const arrowYCenter = (middlewareData.arrow?.y ?? 0) + resolvedArrowHeight / 2;
      let x = "";
      let y = "";

      if (placedSide === "bottom") {
        x = isArrowHidden ? noArrowAlign : `${arrowXCenter}px`;
        y = `${-resolvedArrowHeight}px`;
      } else if (placedSide === "top") {
        x = isArrowHidden ? noArrowAlign : `${arrowXCenter}px`;
        y = `${rects.floating.height + resolvedArrowHeight}px`;
      } else if (placedSide === "right") {
        x = `${-resolvedArrowHeight}px`;
        y = isArrowHidden ? noArrowAlign : `${arrowYCenter}px`;
      } else if (placedSide === "left") {
        x = `${rects.floating.width + resolvedArrowHeight}px`;
        y = isArrowHidden ? noArrowAlign : `${arrowYCenter}px`;
      }

      return { data: { x, y } };
    }
  };
}

function schedulePopperUpdate(content, handlers) {
  if (popperContentHandlers.get(content) !== handlers) {
    return;
  }

  handlers.pending = true;
  if (handlers.frame || handlers.running) {
    return;
  }

  handlers.frame = requestAnimationFrame(handlers.runUpdate);
}

function initializeUpdates(content, handlers) {
  handlers.update = () => schedulePopperUpdate(content, handlers);
  handlers.runUpdate = async () => {
    handlers.frame = 0;
    if (popperContentHandlers.get(content) !== handlers) {
      return;
    }

    handlers.pending = false;
    handlers.running = true;
    try {
      await updateRegisteredPopperContent(content, handlers);
    } catch (error) {
      if (popperContentHandlers.get(content) === handlers) {
        console.error(error);
      }
    } finally {
      handlers.running = false;
      if (handlers.pending) {
        schedulePopperUpdate(content, handlers);
      }
    }
  };
}

async function updateRegisteredPopperContent(content, handlers) {
  const revision = handlers.revision;
  const floating = getFloatingUi();
  const contentSurface = handlers.content.firstElementChild || handlers.content;
  const contentZIndex = globalThis.getComputedStyle?.(contentSurface)?.zIndex;

  const options = handlers.options || {};
  const arrowRect = handlers.arrow?.getBoundingClientRect?.() || null;
  const arrowWidth = arrowRect?.width || 0;
  const arrowHeight = arrowRect?.height || 0;
  const cached = handlers.positioning;
  let positioning = cached;
  if (!cached || cached.revision !== revision || cached.arrowWidth !== arrowWidth || cached.arrowHeight !== arrowHeight || cached.hasBoundarySelectors) {
    positioning = buildPositioning(handlers, floating, options, arrowWidth, arrowHeight);
    handlers.positioning = positioning;
  }
  const { middleware, size } = positioning;
  size.availableWidth = size.availableHeight = size.anchorWidth = size.anchorHeight = 0;

  const position = await floating.computePosition(handlers.reference, handlers.content, {
    strategy: "fixed",
    placement: getPlacement(options),
    middleware
  });

  // Options may change or the component may be replaced while Floating UI awaits layout.
  if (popperContentHandlers.get(content) !== handlers || handlers.revision !== revision) {
    return;
  }

  const [placedSide, placedAlign] = getSideAndAlign(position.placement);
  const arrowData = position.middlewareData.arrow;
  const transformOriginData = position.middlewareData.transformOrigin || {};
  const nextPosition = {
    placedSide,
    placedAlign,
    zIndex: contentZIndex && contentZIndex !== "auto" ? contentZIndex : null,
    left: position.x,
    top: position.y,
    availableWidth: size.availableWidth,
    availableHeight: size.availableHeight,
    anchorWidth: size.anchorWidth,
    anchorHeight: size.anchorHeight,
    arrowX: arrowData?.x ?? null,
    arrowY: arrowData?.y ?? null,
    shouldHideArrow: arrowData?.centerOffset !== 0,
    hidden: options.hideWhenDetached === true && position.middlewareData.hide?.referenceHidden === true,
    transformOriginX: transformOriginData.x || "50%",
    transformOriginY: transformOriginData.y || "50%"
  };

  if (isSamePosition(handlers.lastPosition, nextPosition)) {
    return;
  }

  const previous = handlers.lastPosition;
  handlers.lastPosition = nextPosition;
  applyPositionStyles(handlers);
  if (previous && previous.placedSide === nextPosition.placedSide && previous.placedAlign === nextPosition.placedAlign && previous.hidden === nextPosition.hidden) return;
  handlers.callback = handlers.dotNetRef.invokeMethodAsync(
    "HandlePositionChanged",
    nextPosition.placedSide,
    nextPosition.placedAlign,
    nextPosition.left,
    nextPosition.top,
    nextPosition.availableWidth,
    nextPosition.availableHeight,
    nextPosition.anchorWidth,
    nextPosition.anchorHeight,
    nextPosition.arrowX,
    nextPosition.arrowY,
    nextPosition.shouldHideArrow,
    nextPosition.hidden,
    nextPosition.transformOriginX,
    nextPosition.transformOriginY,
    nextPosition.zIndex
  );
  await handlers.callback;
}

function buildPositioning(handlers, floating, options, arrowWidth, arrowHeight) {
  const selectors = getCollisionBoundarySelectors(options);
  const boundary = getCollisionBoundary(selectors);
  const detectOverflowOptions = {
    padding: getCollisionPadding(options),
    rootBoundary: boundary.length ? "document" : "viewport",
    altBoundary: false
  };
  if (boundary.length) detectOverflowOptions.boundary = boundary;
  const size = {};
  const middleware = [
    floating.offset({
      mainAxis: Number(options.sideOffset || 0) + arrowHeight,
      alignmentAxis: Number(options.alignOffset || 0)
    })
  ];

  if (options.avoidCollisions !== false) {
    middleware.push(
      floating.flip(detectOverflowOptions),
      floating.shift({
        mainAxis: true,
        crossAxis: false,
        limiter: options.sticky === "always" ? undefined : floating.limitShift(),
        ...detectOverflowOptions
      })
    );
  }

  middleware.push(
    floating.size({
      ...detectOverflowOptions,
      apply({ rects, availableWidth: width, availableHeight: height }) {
        size.availableWidth = width;
        size.availableHeight = height;
        size.anchorWidth = rects.reference.width;
        size.anchorHeight = rects.reference.height;
      }
    })
  );

  if (handlers.arrow) {
    middleware.push(floating.arrow({ element: handlers.arrow, padding: Number(options.arrowPadding || 0) }));
  }

  middleware.push(transformOriginMiddleware(arrowWidth, arrowHeight));

  if (options.hideWhenDetached === true) {
    middleware.push(floating.hide({ strategy: "referenceHidden", ...detectOverflowOptions }));
  }

  return { middleware, size, arrowWidth, arrowHeight, revision: handlers.revision, hasBoundarySelectors: selectors.length > 0 };
}

function applyPositionStyles(handlers) {
  const p = handlers.lastPosition;
  if (!p) return;
  const values = {
    "--bradix-popper-left": `${p.left}px`, "--bradix-popper-top": `${p.top}px`,
    "--radix-popper-available-width": `${p.availableWidth}px`, "--radix-popper-available-height": `${p.availableHeight}px`,
    "--radix-popper-anchor-width": `${p.anchorWidth}px`, "--radix-popper-anchor-height": `${p.anchorHeight}px`,
    "--radix-popper-transform-origin": `${p.transformOriginX} ${p.transformOriginY}`,
    "--bradix-popper-visibility": p.hidden ? "hidden" : "visible",
    "--bradix-popper-pointer-events": p.hidden ? "none" : "auto",
    "--bradix-popper-z-index": p.zIndex ?? "revert-layer",
    "--bradix-popper-arrow-x": p.arrowX === null ? "auto" : `${p.arrowX}px`,
    "--bradix-popper-arrow-y": p.arrowY === null ? "auto" : `${p.arrowY}px`,
    "--bradix-popper-arrow-visibility": p.shouldHideArrow ? "hidden" : "inherit"
  };
  for (const [name, value] of Object.entries(values))
    if (handlers.content.style.getPropertyValue(name) !== value) handlers.content.style.setProperty(name, value);
}
function observePositionStyles(handlers) {
  // Blazor may replace the style attribute when consumer styles change.
  handlers.styles = new MutationObserver(() => {
    if (popperContentHandlers.get(handlers.content) === handlers) applyPositionStyles(handlers);
  });
  handlers.styles.observe(handlers.content, { attributes: true, attributeFilter: ["style"] });
}

function isSamePosition(previous, next) {
  return previous &&
    previous.zIndex === next.zIndex &&
    previous.placedSide === next.placedSide &&
    previous.placedAlign === next.placedAlign &&
    previous.left === next.left &&
    previous.top === next.top &&
    previous.availableWidth === next.availableWidth &&
    previous.availableHeight === next.availableHeight &&
    previous.anchorWidth === next.anchorWidth &&
    previous.anchorHeight === next.anchorHeight &&
    previous.arrowX === next.arrowX &&
    previous.arrowY === next.arrowY &&
    previous.shouldHideArrow === next.shouldHideArrow &&
    previous.hidden === next.hidden &&
    previous.transformOriginX === next.transformOriginX &&
    previous.transformOriginY === next.transformOriginY;
}

function getAnchorRect(anchor) {
  const rect = anchor.getBoundingClientRect();

  if ((rect.width > 0 || rect.height > 0) || !anchor.firstElementChild) {
    return rect;
  }

  return anchor.firstElementChild.getBoundingClientRect();
}

function getAnchorContextElement(anchor) {
  const rect = anchor.getBoundingClientRect();

  if ((rect.width > 0 || rect.height > 0) || !(anchor.firstElementChild instanceof Element)) {
    return anchor;
  }

  return anchor.firstElementChild;
}

function createAnchorReference(anchor) {
  const contextElement = getAnchorContextElement(anchor);

  return {
    contextElement,
    getBoundingClientRect() {
      return getAnchorRect(anchor);
    },
    getClientRects() {
      return contextElement.getClientRects?.() ?? [];
    }
  };
}

function createVirtualAnchor(x, y) {
  return {
    getBoundingClientRect() {
      return DOMRect.fromRect({
        x,
        y,
        width: 0,
        height: 0
      });
    },
    getClientRects() {
      return [];
    }
  };
}

function observeAutoUpdate(handlers) {
  const floating = getFloatingUi();
  handlers.animationFrame = handlers.options?.updatePositionStrategy === "always";
  handlers.cleanup = floating.autoUpdate(handlers.reference, handlers.content, handlers.update, {
    animationFrame: handlers.animationFrame
  });
}

function reconnect(content) {
  const handlers = popperContentHandlers.get(content);
  if (!handlers) {
    return;
  }

  handlers.cleanup?.();
  handlers.revision++;
  handlers.lastPosition = null;
  observeAutoUpdate(handlers);
}

export function registerPopperContent(anchor, content, arrow, dotNetRef, options) {
  if (!anchor || !content) {
    return;
  }

  unregisterPopperContent(content);

  const resolvedArrow = arrow instanceof Element ? arrow : null;

  const handlers = {
    anchor,
    reference: createAnchorReference(anchor),
    content,
    arrow: resolvedArrow,
    dotNetRef,
    options: options || {},
    cleanup: null,
    frame: 0,
    running: false,
    pending: false,
    revision: 0,
    lastPosition: null
  };
  initializeUpdates(content, handlers);
  popperContentHandlers.set(content, handlers);
  observePositionStyles(handlers);

  reconnect(content);
}

export function registerPopperContentBySelector(anchorSelector, content, arrow, dotNetRef, options) {
  if (!anchorSelector || !content) {
    return;
  }

  const anchor = document.getElementById(anchorSelector) || document.querySelector(anchorSelector);

  if (!anchor) {
    return;
  }

  registerPopperContent(anchor, content, arrow, dotNetRef, options);
}

export function registerVirtualPopperContent(content, arrow, dotNetRef, x, y, options) {
  if (!content) {
    return;
  }

  unregisterPopperContent(content);

  const resolvedArrow = arrow instanceof Element ? arrow : null;

  const handlers = {
    anchor: null,
    reference: createVirtualAnchor(x, y),
    content,
    arrow: resolvedArrow,
    dotNetRef,
    options: options || {},
    cleanup: null,
    frame: 0,
    running: false,
    pending: false,
    revision: 0,
    lastPosition: null
  };
  initializeUpdates(content, handlers);
  popperContentHandlers.set(content, handlers);
  observePositionStyles(handlers);

  reconnect(content);
}

export function updatePopperContent(content, arrow, options) {
  const handlers = popperContentHandlers.get(content);
  if (!handlers) {
    return;
  }

  handlers.arrow = arrow instanceof Element ? arrow : null;
  handlers.options = options || {};
  if (handlers.animationFrame !== (handlers.options.updatePositionStrategy === "always")) {
    reconnect(content);
  } else {
    handlers.revision++;
    handlers.update();
  }
}

export function updateVirtualPopperContent(content, arrow, x, y, options) {
  const handlers = popperContentHandlers.get(content);
  if (!handlers) {
    return;
  }

  handlers.reference = createVirtualAnchor(x, y);
  handlers.arrow = arrow instanceof Element ? arrow : null;
  handlers.options = options || {};
  reconnect(content);
}

export function unregisterPopperContent(content) {
  const handlers = popperContentHandlers.get(content);
  if (!handlers) {
    return;
  }

  handlers.cleanup?.();
  handlers.styles?.disconnect();
  cancelAnimationFrame(handlers.frame);
  handlers.frame = 0;
  popperContentHandlers.delete(content);
  // Keep the .NET reference alive until an already-dispatched callback settles.
  return handlers.callback?.catch(() => {});
}
