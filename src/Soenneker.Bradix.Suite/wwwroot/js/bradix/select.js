import { cssEscape } from "./core/dom.js";
import { getAdjacentTabTarget } from "./core/focus.js";

const selectItemAlignedPositionElements = new Map();
const selectWindowDismissElements = new Map();
const selectContentPointerTrackerElements = new Map();
const selectContentKeyboardElements = new Map();
const selectViewportElements = new Map();
const selectViewportHandlers = new WeakMap();
const selectContentPointerTrackers = new WeakMap();
const selectContentKeyboardHandlers = new WeakMap();
const selectWindowDismissHandlers = new WeakMap();
const selectItemAlignedHandlers = new WeakMap();

const selectContentKeyboardKeys = new Set([
  "ArrowUp",
  "ArrowDown",
  "Home",
  "End",
  "PageUp",
  "PageDown"
]);

const TYPEAHEAD_RESET_MS = 1000;
const POINTER_UP_OPTION_RETRY_COUNT = 8;

function isSelectViewportScrollEvent(event, viewport) {
  const target = event?.target;
  return viewport instanceof HTMLElement && target instanceof Node && (target === viewport || viewport.contains(target));
}

function invokeDotNetSafely(dotNetRef, methodName, ...args) {
  try {
    const invocation = dotNetRef?.invokeMethodAsync?.(methodName, ...args);
    if (invocation && typeof invocation.catch === "function") {
      invocation.catch(() => {});
    }
  } catch {
  }
}

export function registerSelectViewport(viewport, content, wrapper, dotNetRef, registrationId) {
  if (!viewport) {
    return;
  }

  const itemAlignedWrapper = wrapper instanceof HTMLElement && wrapper.getAttribute("data-radix-select-position") === "item-aligned"
    ? wrapper
    : null;

  unregisterSelectViewport(viewport, registrationId);
  if (registrationId) selectViewportElements.set(registrationId, viewport);

  const registration = {
    animationFrameId: 0,
    itemAlignedFrameId: 0,
    scrollTop: undefined, scrollHeight: undefined, viewportHeight: undefined
  };

  const runNotify = () => {
    registration.animationFrameId = 0;
    notify();
  };
  const queueNotify = () => {
    if (registration.animationFrameId || selectViewportHandlers.get(viewport) !== registration) return;
    registration.animationFrameId = requestAnimationFrame(runNotify);
  };
  const notify = () => {
    if (selectViewportHandlers.get(viewport) !== registration) {
      return;
    }

    const contentElement = content || viewport.firstElementChild;
    const scrollTop = viewport.scrollTop;
    const scrollHeight = contentElement ? contentElement.scrollHeight : viewport.scrollHeight;
    const viewportHeight = viewport.offsetHeight;
    if (registration.scrollTop === scrollTop && registration.scrollHeight === scrollHeight &&
        registration.viewportHeight === viewportHeight) return;
    registration.scrollTop = scrollTop;
    registration.scrollHeight = scrollHeight;
    registration.viewportHeight = viewportHeight;
    invokeDotNetSafely(dotNetRef, "HandleViewportMetricsChanged", scrollTop, scrollHeight, viewportHeight);
  };

  const scroll = queueNotify;
  viewport.addEventListener("scroll", scroll);

  const viewportResizeObserver = new ResizeObserver(queueNotify);
  viewportResizeObserver.observe(viewport);

  let contentResizeObserver = null;
  if (content) {
    contentResizeObserver = new ResizeObserver(queueNotify);
    contentResizeObserver.observe(content);
  }

  registration.scroll = scroll;
  registration.viewportResizeObserver = viewportResizeObserver;
  registration.contentResizeObserver = contentResizeObserver;

  selectViewportHandlers.set(viewport, registration);
  queueNotify();
  queueItemAlignedPositionFromViewport(viewport, content, itemAlignedWrapper);
}

export function unregisterSelectViewport(viewport, registrationId) {
  stopSelectAutoScroll(viewport);
  viewport = selectViewportElements.get(registrationId) || viewport;
  if (registrationId) selectViewportElements.delete(registrationId);
  const handlers = selectViewportHandlers.get(viewport);
  if (!handlers) {
    return;
  }

  viewport.removeEventListener("scroll", handlers.scroll);
  handlers.viewportResizeObserver.disconnect();
  if (handlers.contentResizeObserver) {
    handlers.contentResizeObserver.disconnect();
  }
  if (handlers.animationFrameId) {
    cancelAnimationFrame(handlers.animationFrameId);
  }
  if (handlers.itemAlignedFrameId) {
    cancelAnimationFrame(handlers.itemAlignedFrameId);
  }

  selectViewportHandlers.delete(viewport);
}

export function registerSelectContentKeyboard(content, dotNetRef, registrationId) {
  if (!content || !dotNetRef) {
    return;
  }

  unregisterSelectContentKeyboard(content, registrationId);
  if (registrationId) selectContentKeyboardElements.set(registrationId, content);

  const registration = {
    search: "",
    searchResetTimeout: 0,
    focusedValue: "",
    dotNetRef
  };

  registration.mutationObserver = new MutationObserver(() => {
    applyFocusedSelectValue(content, registration);
  });
  registration.mutationObserver.observe(content, {
    attributes: true,
    attributeFilter: ["data-highlighted", "data-state", "aria-selected"],
    childList: true,
    subtree: true
  });

  const keydown = (event) => {
    if (event.isComposing || event.keyCode === 229) return;
    const target = event.target;
    if (target !== content && (target?.getAttribute("role") !== "option" || target.closest("[role='listbox']") !== content)) return;
    if (event.key === "Tab" && !event.ctrlKey && !event.altKey && !event.metaKey) {
      event.preventDefault();
      event.stopPropagation();
      event.stopImmediatePropagation?.();
      const option = getCurrentSelectOption(content, getEnabledSelectOptions(content));
      invokeDotNetSafely(dotNetRef, "HandleContentTab", option?.getAttribute("data-value") ?? null, !!event.shiftKey);
      return;
    }
    if (event.ctrlKey || event.altKey || event.metaKey) {
      return;
    }

    if (event.key === "Enter" || ((event.key === " " || event.key === "Spacebar") && !registration.search)) {
      if (target === content || target.hasAttribute("data-disabled") || target.getAttribute("aria-disabled") === "true") return;
      event.preventDefault();
      event.stopPropagation();
      invokeDotNetSafely(dotNetRef, "HandleOptionActivation", target.getAttribute("data-value"));
      return;
    }

    if (!selectContentKeyboardKeys.has(event.key) && event.key.length !== 1) {
      return;
    }

    event.preventDefault();
    event.stopPropagation();
    event.stopImmediatePropagation?.();

    if (focusSelectContentKeyboardTarget(content, event.key, registration)) {
      return;
    }

    invokeDotNetSafely(dotNetRef, "HandleDelegatedContentKeyDown", createSelectKeyboardEventSnapshot(event));
  };

  content.addEventListener("keydown", keydown, true);
  registration.keydown = keydown;
  selectContentKeyboardHandlers.set(content, registration);
}

export function unregisterSelectContentKeyboard(content, registrationId) {
  content = selectContentKeyboardElements.get(registrationId) || content;
  if (registrationId) selectContentKeyboardElements.delete(registrationId);
  if (!content) {
    return;
  }

  const handlers = selectContentKeyboardHandlers.get(content);

  if (!handlers) {
    return;
  }

  content.removeEventListener("keydown", handlers.keydown, true);
  clearTimeout(handlers.searchResetTimeout);
  handlers.mutationObserver?.disconnect();
  selectContentKeyboardHandlers.delete(content);
}

function createSelectKeyboardEventSnapshot(event) {
  return {
    key: event.key || "",
    code: event.code || "",
    ctrlKey: !!event.ctrlKey,
    shiftKey: !!event.shiftKey,
    altKey: !!event.altKey,
    metaKey: !!event.metaKey,
    repeat: !!event.repeat,
    defaultPrevented: !!event.defaultPrevented,
    targetId: event.target instanceof HTMLElement && event.target.id ? event.target.id : "",
    ancestorIds: []
  };
}

function focusSelectContentKeyboardTarget(content, key, registration) {
  const options = getEnabledSelectOptions(content);

  if (options.length === 0) {
    return false;
  }

  const current = getCurrentSelectOption(content, options);
  let target = null;

  switch (key) {
    case "Home":
    case "PageUp":
      target = options[0];
      break;
    case "End":
    case "PageDown":
      target = options[options.length - 1];
      break;
    case "ArrowUp":
      target = getAdjacentSelectOption(options, current, -1);
      break;
    case "ArrowDown":
      target = getAdjacentSelectOption(options, current, 1);
      break;
    default:
      if (key.length === 1) {
        target = getTypeaheadSelectOption(options, current, key, registration);
      }
      break;
  }

  if (!target) {
    return false;
  }

  if (target === document.activeElement) {
    return true;
  }

  registration.focusedValue = target.getAttribute("data-value") || "";
  setHighlightedSelectOption(content, target);
  invokeDotNetSafely(registration.dotNetRef, "HandleDelegatedContentFocusedValueChanged", registration.focusedValue);
  target.focus({ preventScroll: true });
  target.scrollIntoView({ block: "nearest" });
  return true;
}

function applyFocusedSelectValue(content, registration) {
  if (!registration.focusedValue) {
    return;
  }

  const target = content.querySelector(`[role='option'][data-value="${cssEscape(registration.focusedValue)}"]`);

  if (!target || target.hasAttribute("data-highlighted")) {
    return;
  }

  setHighlightedSelectOption(content, target);
}

function getEnabledSelectOptions(content) {
  return content.querySelectorAll("[role='option']:not([data-disabled]):not([aria-disabled='true'])");
}

function getCurrentSelectOption(content, options) {
  const active = document.activeElement instanceof HTMLElement && content.contains(document.activeElement)
    ? document.activeElement.closest("[role='option']")
    : null;

  let highlighted = null;
  let checked = null;
  for (const option of options) {
    if (option === active) return active;
    if (highlighted === null && option.hasAttribute("data-highlighted")) highlighted = option;
    if (checked === null && option.getAttribute("data-state") === "checked") checked = option;
  }
  return highlighted || checked || options[0];
}

function indexOfSelectOption(options, current) {
  for (let i = 0; i < options.length; i++) if (options[i] === current) return i;
  return -1;
}

function getAdjacentSelectOption(options, current, delta) {
  const currentIndex = Math.max(indexOfSelectOption(options, current), 0);
  return options[Math.max(0, Math.min(currentIndex + delta, options.length - 1))];
}

function getTypeaheadSelectOption(options, current, key, registration) {
  clearTimeout(registration.searchResetTimeout);
  const normalizedKey = key.toLowerCase();
  registration.search += normalizedKey;
  registration.resetSearch ??= () => { registration.search = ""; };
  registration.searchResetTimeout = setTimeout(registration.resetSearch, TYPEAHEAD_RESET_MS);

  const currentIndex = Math.max(indexOfSelectOption(options, current), -1);
  let repeatedCharacterSearch = registration.search.length > 1;

  if (repeatedCharacterSearch) {
    for (const character of registration.search) {
      if (character !== normalizedKey) {
        repeatedCharacterSearch = false;
        break;
      }
    }
  }

  const search = repeatedCharacterSearch ? normalizedKey : registration.search;
  let target = findTypeaheadOption(options, search, currentIndex + 1);

  if (!target && registration.search !== normalizedKey) {
    registration.search = normalizedKey;
    target = findTypeaheadOption(options, registration.search, currentIndex + 1);
  }

  return target;
}

function findTypeaheadOption(options, search, startIndex) {
  for (let offset = 0; offset < options.length; offset++) {
    const option = options[(startIndex + offset) % options.length];

    if ((option.textContent || "").trim().toLowerCase().startsWith(search)) {
      return option;
    }
  }

  return undefined;
}

function setHighlightedSelectOption(content, target) {
  for (const option of content.querySelectorAll("[role='option'][data-highlighted]")) {
    if (option !== target) {
      option.removeAttribute("data-highlighted");
      if (option.getAttribute("aria-selected") === "true") {
        option.setAttribute("aria-selected", "false");
      }
    }
  }

  target.setAttribute("data-highlighted", "");
  if (target.getAttribute("data-state") === "checked") {
    target.setAttribute("aria-selected", "true");
  }
}

const autoScrollLoops = new WeakMap();
export function stopSelectAutoScroll(viewport, generation = null) {
  const loop = autoScrollLoops.get(viewport);
  if (!loop || (generation !== null && loop.generation !== generation)) return;
  clearTimeout(loop.timer);
  loop.stopped = true;
  if (generation === null) autoScrollLoops.delete(viewport);
}
export function startSelectAutoScroll(viewport, item, upward, generation) {
  if (autoScrollLoops.get(viewport)?.generation >= generation) return;
  stopSelectAutoScroll(viewport);
  if (!viewport || !item) return;
  const loop = { timer: 0, generation };
  autoScrollLoops.set(viewport, loop);
  const step = () => {
    if (autoScrollLoops.get(viewport) !== loop || loop.stopped) return;
    if (!viewport.isConnected || !item.isConnected) { stopSelectAutoScroll(viewport); return; }
    scrollSelectViewportByItem(viewport, item, upward);
    loop.timer = setTimeout(step, 50);
  };
  step();
}

export function scrollSelectViewportByItem(viewport, item, upward) {
  if (!viewport || !item) {
    return;
  }

  const delta = item.offsetHeight || 0;
  viewport.scrollTop = upward ? viewport.scrollTop - delta : viewport.scrollTop + delta;
}

export function registerSelectContentPointerTracker(content, dotNetRef, pageX, pageY, registrationId) {
  if (!content) {
    return;
  }

  unregisterSelectContentPointerTracker(content, registrationId);
  if (registrationId) selectContentPointerTrackerElements.set(registrationId, content);

  const registration = {};

  const pointerMoveDelta = { x: 0, y: 0 };

  const handlePointerMove = (event) => {
    if (selectContentPointerTrackers.get(content) !== registration) {
      return;
    }

    pointerMoveDelta.x = Math.abs(Math.round(event.pageX) - Math.round(pageX || 0));
    pointerMoveDelta.y = Math.abs(Math.round(event.pageY) - Math.round(pageY || 0));
  };

  const handlePointerUp = (event) => {
    if (selectContentPointerTrackers.get(content) !== registration) {
      return;
    }

    document.removeEventListener("pointermove", handlePointerMove);
    selectContentPointerTrackers.delete(content);
    if (registrationId) selectContentPointerTrackerElements.delete(registrationId);

    const withinPointerTolerance = pointerMoveDelta.x <= 10 && pointerMoveDelta.y <= 10;
    const target = event.target;
    const targetInsideContent = !!target && content.contains(target);
    const shouldClose = !withinPointerTolerance && !!target && !targetInsideContent;

    if (withinPointerTolerance) {
      event.preventDefault();
      event.stopPropagation();
      event.stopImmediatePropagation?.();
      invokeDotNetSafely(dotNetRef, "HandleTriggerPointerGuardResult", true, false);
      return;
    }

    invokeDotNetSafely(dotNetRef, "HandleTriggerPointerGuardResult", false, shouldClose);
  };

  document.addEventListener("pointermove", handlePointerMove);
  document.addEventListener("pointerup", handlePointerUp, { capture: true, once: true });
  registration.handlePointerMove = handlePointerMove;
  registration.handlePointerUp = handlePointerUp;
  selectContentPointerTrackers.set(content, registration);
}

export function unregisterSelectContentPointerTracker(content, registrationId) {
  content = selectContentPointerTrackerElements.get(registrationId) || content;
  if (registrationId) selectContentPointerTrackerElements.delete(registrationId);
  const handlers = selectContentPointerTrackers.get(content);
  if (!handlers) {
    return;
  }

  document.removeEventListener("pointermove", handlers.handlePointerMove);
  document.removeEventListener("pointerup", handlers.handlePointerUp, true);
  selectContentPointerTrackers.delete(content);
}

export function getSelectOptionValueAtPoint(clientX, clientY) {
  return new Promise((resolve) => {
    let attempts = 0;

    const read = () => {
      const target = document.elementFromPoint(clientX, clientY);
      const option = target instanceof HTMLElement
        ? target.closest("[role='option']")
        : null;

      if (!option) {
        if (attempts < POINTER_UP_OPTION_RETRY_COUNT) {
          attempts += 1;
          requestAnimationFrame(read);
          return;
        }

        resolve(null);
        return;
      }

      if (option.hasAttribute("data-disabled") || option.getAttribute("aria-disabled") === "true") {
        resolve(null);
        return;
      }

      resolve(option.getAttribute("data-value"));
    };

    requestAnimationFrame(read);
  });
}

export function registerSelectWindowDismiss(content, dotNetRef, registrationId) {
  if (!content || !dotNetRef) return;
  unregisterSelectWindowDismiss(content, registrationId);
  if (registrationId) selectWindowDismissElements.set(registrationId, content);
  const ownerWindow = content.ownerDocument.defaultView;
  if (!ownerWindow) return;
  const registration = {};
  const initialWidth = ownerWindow.innerWidth;
  const dismiss = () => {
    if (selectWindowDismissHandlers.get(content) === registration) {
      invokeDotNetSafely(dotNetRef, "HandleWindowDismiss");
    }
  };
  // Mobile keyboards and browser chrome resize height without changing layout width.
  // Existing positioning observers handle those changes without losing the selection.
  const resize = () => { if (ownerWindow.innerWidth !== initialWidth) dismiss(); };
  ownerWindow.addEventListener("blur", dismiss);
  ownerWindow.addEventListener("resize", resize);
  Object.assign(registration, { dismiss, resize, ownerWindow });
  selectWindowDismissHandlers.set(content, registration);
}

export function unregisterSelectWindowDismiss(content, registrationId) {
  content = selectWindowDismissElements.get(registrationId) || content;
  if (registrationId) selectWindowDismissElements.delete(registrationId);
  const handlers = selectWindowDismissHandlers.get(content);
  if (!handlers) return;
  handlers.ownerWindow.removeEventListener("blur", handlers.dismiss);
  handlers.ownerWindow.removeEventListener("resize", handlers.resize);
  selectWindowDismissHandlers.delete(content);
}

export function registerSelectItemAlignedPosition(wrapper, content, viewport, trigger, valueNode, selectedItem, selectedItemText, dir, registrationId) {
  if (!(wrapper instanceof HTMLElement)
    || !(content instanceof HTMLElement)
    || !(viewport instanceof HTMLElement)
    || !(trigger instanceof HTMLElement)
    || !(valueNode instanceof HTMLElement)
    || !(selectedItem instanceof HTMLElement)
    || !(selectedItemText instanceof HTMLElement)) {
    return;
  }

  unregisterSelectItemAlignedPosition(wrapper, registrationId);
  if (registrationId) selectItemAlignedPositionElements.set(registrationId, wrapper);

  const state = {
    content,
    viewport,
    trigger,
    valueNode,
    selectedItem,
    selectedItemText,
    dir,
    animationFrameId: 0,
    hasPositioned: false
  };
  const updateNow = (preserveViewportScroll = state.hasPositioned) => {
    if (state.animationFrameId) {
      cancelAnimationFrame(state.animationFrameId);
      state.animationFrameId = 0;
    }

    positionSelectItemAligned(
      wrapper,
      state.content,
      state.viewport,
      state.trigger,
      state.valueNode,
      state.selectedItem,
      state.selectedItemText,
      state.dir,
      preserveViewportScroll
    );
    state.hasPositioned = true;
  };
  const runUpdate = () => {
    state.animationFrameId = 0;
    if (selectItemAlignedHandlers.get(wrapper)?.state === state) updateNow();
  };
  const update = (event) => {
    if (selectItemAlignedHandlers.get(wrapper)?.state !== state) return;
    if (event instanceof Event && isSelectViewportScrollEvent(event, state.viewport)) {
      return;
    }

    if (state.animationFrameId) {
      return;
    }

    state.animationFrameId = requestAnimationFrame(runUpdate);
  };
  const resizeObserver = new ResizeObserver(update);

  resizeObserver.observe(content);
  if (viewport) {
    resizeObserver.observe(viewport);
  }
  if (trigger) {
    resizeObserver.observe(trigger);
  }
  if (selectedItem) {
    resizeObserver.observe(selectedItem);
  }
  if (selectedItemText) {
    resizeObserver.observe(selectedItemText);
  }

  window.addEventListener("resize", update);
  window.addEventListener("scroll", update, true);

  selectItemAlignedHandlers.set(wrapper, {
    update,
    updateNow,
    resizeObserver,
    state
  });

  state.animationFrameId = requestAnimationFrame(runUpdate);
}

export function updateSelectItemAlignedPosition(wrapper, content, viewport, trigger, valueNode, selectedItem, selectedItemText, dir) {
  const handlers = selectItemAlignedHandlers.get(wrapper);

  if (!handlers) {
    registerSelectItemAlignedPosition(wrapper, content, viewport, trigger, valueNode, selectedItem, selectedItemText, dir);
    return;
  }

  const state = handlers.state;
  const canReuseRegistration =
    state.content === content &&
    state.viewport === viewport &&
    state.trigger === trigger &&
    state.valueNode === valueNode &&
    state.selectedItem === selectedItem &&
    state.selectedItemText === selectedItemText;

  if (!canReuseRegistration) {
    registerSelectItemAlignedPosition(wrapper, content, viewport, trigger, valueNode, selectedItem, selectedItemText, dir);
    return;
  }

  state.dir = dir;
  handlers.updateNow();
}

export function unregisterSelectItemAlignedPosition(wrapper, registrationId) {
  wrapper = selectItemAlignedPositionElements.get(registrationId) || wrapper;
  if (registrationId) selectItemAlignedPositionElements.delete(registrationId);
  const handlers = selectItemAlignedHandlers.get(wrapper);
  if (!handlers) {
    return;
  }

  if (handlers.state.animationFrameId) {
    cancelAnimationFrame(handlers.state.animationFrameId);
  }

  handlers.resizeObserver.disconnect();
  window.removeEventListener("resize", handlers.update);
  window.removeEventListener("scroll", handlers.update, true);
  selectItemAlignedHandlers.delete(wrapper);
}

function clampValue(value, min, max) {
  return Math.min(Math.max(value, min), max);
}

function queueItemAlignedPositionFromViewport(viewport, content, wrapper) {
  if (!viewport || !content || !(wrapper instanceof HTMLElement) || wrapper.getAttribute("data-radix-select-position") !== "item-aligned") {
    return;
  }

  const registration = selectViewportHandlers.get(viewport);
  if (!registration) {
    return;
  }

  if (registration.itemAlignedFrameId) {
    cancelAnimationFrame(registration.itemAlignedFrameId);
  }

  registration.itemAlignedFrameId = requestAnimationFrame(() => {
    registration.itemAlignedFrameId = 0;

    if (selectViewportHandlers.get(viewport) !== registration) {
      return;
    }

    const trigger = content.id
      ? document.querySelector(`[role='combobox'][aria-controls='${CSS.escape(content.id)}']`)
      : null;
    const valueNode = trigger ? trigger.querySelector("span") : null;
    const selectedItem = content.querySelector("[role='option'][data-highlighted]")
      || content.querySelector("[role='option'][data-state='checked']")
      || content.querySelector("[role='option']:not([data-disabled])")
      || content.querySelector("[role='option']");
    const selectedItemText = selectedItem
      ? document.getElementById(selectedItem.getAttribute("aria-labelledby") || "")
      : null;

    if (!trigger || !valueNode || !selectedItem || !selectedItemText) {
      return;
    }

    updateSelectItemAlignedPosition(
      wrapper,
      content,
      viewport,
      trigger,
      valueNode,
      selectedItem,
      selectedItemText,
      content.getAttribute("dir") || "ltr"
    );
  });
}

function positionSelectItemAligned(wrapper, content, viewport, trigger, valueNode, selectedItem, selectedItemText, dir, preserveViewportScroll = false) {
  if (!wrapper || !content || !viewport || !trigger || !valueNode || !selectedItem || !selectedItemText) {
    return;
  }

  const CONTENT_MARGIN = 10;
  const triggerRect = trigger.getBoundingClientRect();
  const contentRect = content.getBoundingClientRect();
  const valueNodeRect = valueNode.getBoundingClientRect();
  const itemTextRect = selectedItemText.getBoundingClientRect();
  const isRtl = dir === "rtl";

  wrapper.style.position = "fixed";
  wrapper.style.display = "flex";
  wrapper.style.flexDirection = "column";
  wrapper.style.margin = `${CONTENT_MARGIN}px 0`;
  wrapper.style.top = "";
  wrapper.style.right = "";
  wrapper.style.bottom = "";
  wrapper.style.left = "";
  wrapper.style.zIndex = window.getComputedStyle(content).zIndex;

  if (!isRtl) {
    const itemTextOffset = itemTextRect.left - contentRect.left;
    const left = valueNodeRect.left - itemTextOffset;
    const leftDelta = triggerRect.left - left;
    const minContentWidth = Math.max(triggerRect.width, triggerRect.width + leftDelta);
    const contentWidth = Math.max(minContentWidth, contentRect.width);
    const rightEdge = window.innerWidth - CONTENT_MARGIN;
    const clampedLeft = clampValue(left, CONTENT_MARGIN, Math.max(CONTENT_MARGIN, rightEdge - contentWidth));
    wrapper.style.minWidth = `${minContentWidth}px`;
    content.style.minWidth = `${minContentWidth}px`;
    wrapper.style.left = `${clampedLeft}px`;
  } else {
    const itemTextOffset = contentRect.right - itemTextRect.right;
    const right = window.innerWidth - valueNodeRect.right - itemTextOffset;
    const rightDelta = window.innerWidth - triggerRect.right - right;
    const minContentWidth = Math.max(triggerRect.width, triggerRect.width + rightDelta);
    const contentWidth = Math.max(minContentWidth, contentRect.width);
    const leftEdge = window.innerWidth - CONTENT_MARGIN;
    const clampedRight = clampValue(right, CONTENT_MARGIN, Math.max(CONTENT_MARGIN, leftEdge - contentWidth));
    wrapper.style.minWidth = `${minContentWidth}px`;
    content.style.minWidth = `${minContentWidth}px`;
    wrapper.style.right = `${clampedRight}px`;
  }

  const availableHeight = window.innerHeight - CONTENT_MARGIN * 2;
  const itemsHeight = viewport.scrollHeight;
  const contentStyles = getComputedStyle(content);
  const contentBorderTopWidth = parseInt(contentStyles.borderTopWidth || "0", 10);
  const contentPaddingTop = parseInt(contentStyles.paddingTop || "0", 10);
  const contentBorderBottomWidth = parseInt(contentStyles.borderBottomWidth || "0", 10);
  const contentPaddingBottom = parseInt(contentStyles.paddingBottom || "0", 10);
  const fullContentHeight = contentBorderTopWidth + contentPaddingTop + itemsHeight + contentPaddingBottom + contentBorderBottomWidth;
  const minContentHeight = Math.min(selectedItem.offsetHeight * 5, fullContentHeight);

  const viewportStyles = getComputedStyle(viewport);
  const viewportPaddingTop = parseInt(viewportStyles.paddingTop || "0", 10);
  const viewportPaddingBottom = parseInt(viewportStyles.paddingBottom || "0", 10);

  const topEdgeToTriggerMiddle = triggerRect.top + triggerRect.height / 2 - CONTENT_MARGIN;
  const triggerMiddleToBottomEdge = availableHeight - topEdgeToTriggerMiddle;
  const selectedItemHalfHeight = selectedItem.offsetHeight / 2;
  const itemOffsetMiddle = selectedItem.offsetTop + selectedItemHalfHeight;
  const contentTopToItemMiddle = contentBorderTopWidth + contentPaddingTop + itemOffsetMiddle;
  const itemMiddleToContentBottom = fullContentHeight - contentTopToItemMiddle;
  const items = viewport.querySelectorAll("[role='option']");
  const willAlignWithoutTopOverflow = contentTopToItemMiddle <= topEdgeToTriggerMiddle;

  if (willAlignWithoutTopOverflow) {
    const isLastItem = items.length > 0 && selectedItem === items[items.length - 1];
    wrapper.style.bottom = "0px";
    const viewportOffsetBottom = content.clientHeight - viewport.offsetTop - viewport.offsetHeight;
    const clampedTriggerMiddleToBottomEdge = Math.max(
      triggerMiddleToBottomEdge,
      selectedItemHalfHeight + (isLastItem ? viewportPaddingBottom : 0) + viewportOffsetBottom + contentBorderBottomWidth
    );
    wrapper.style.height = `${contentTopToItemMiddle + clampedTriggerMiddleToBottomEdge}px`;
    wrapper.style.justifyContent = "";
  } else {
    const isFirstItem = items.length > 0 && selectedItem === items[0];
    wrapper.style.top = "0px";
    const clampedTopEdgeToTriggerMiddle = Math.max(
      topEdgeToTriggerMiddle,
      contentBorderTopWidth + viewport.offsetTop + (isFirstItem ? viewportPaddingTop : 0) + selectedItemHalfHeight
    );
    wrapper.style.height = `${clampedTopEdgeToTriggerMiddle + itemMiddleToContentBottom}px`;
    if (!preserveViewportScroll) {
      viewport.scrollTop = contentTopToItemMiddle - topEdgeToTriggerMiddle + viewport.offsetTop;
    }
  }

  wrapper.style.minHeight = `${minContentHeight}px`;
  wrapper.style.maxHeight = `${availableHeight}px`;
  content.style.boxSizing = "border-box";
  content.style.maxHeight = "100%";
}

export function focusSelectTabTarget(trigger, backward) {
  if (!trigger?.isConnected) return;
  const target = getAdjacentTabTarget(trigger, backward);
  (target || trigger).focus();
}
