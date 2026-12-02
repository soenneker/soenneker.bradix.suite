import { containsOverlay } from "./core/dom.js";
import {
  getTabbableCandidates,
  getTabbableEdges,
  focusElement,
  focusFirst,
  removeLinks
} from "./core/focus.js";

const focusScopeHandlers = new WeakMap();
const focusScopeElements = new Map();
const focusScopeStack = [];

function containsPortalTarget(scope, target) {
  if (scope.contains(target)) return true;
  const id = scope.getAttribute?.("data-bradix-focus-scope");
  return !!id && !!target?.closest?.(`[data-bradix-focus-owners~="${id}"]`);
}

function invokeDotNetSafely(dotNetRef, methodName, fallbackValue, ...args) {
  try {
    const invocation = dotNetRef?.invokeMethodAsync?.(methodName, ...args);
    if (invocation && typeof invocation.then === "function") {
      return invocation.catch(() => fallbackValue);
    }
    return Promise.resolve(invocation ?? fallbackValue);
  } catch {
    return Promise.resolve(fallbackValue);
  }
}

function addFocusScopeToStack(scope) {
  // Stack order runs from innermost to outermost, even if a parent registers late.
  const index = focusScopeStack.findLastIndex(existing =>
    containsPortalTarget(scope.element, existing.element) || containsOverlay(scope.element, existing.element));
  if (index >= 0) {
    scope.paused = true;
    focusScopeStack.splice(index + 1, 0, scope);
    return;
  }
  if (focusScopeStack.length) focusScopeStack[0].paused = true;
  focusScopeStack.unshift(scope);
}

function removeFocusScopeFromStack(scope) {
  const index = focusScopeStack.indexOf(scope);
  if (index >= 0) {
    focusScopeStack.splice(index, 1);
  }
  if (focusScopeStack[0]) {
    focusScopeStack[0].paused = focusScopeStack[0].disposed;
  }
}

export async function registerFocusScope(element, dotNetRef, loop, trapped, preventMountAutoFocus, preventUnmountAutoFocus, invokeMountAutoFocus = true, registrationId) {
  if (!element) {
    return;
  }

  await unregisterFocusScope(element, true, registrationId);
  if (registrationId) focusScopeElements.set(registrationId, element);

  const scope = {
    element,
    dotNetRef,
    loop: !!loop,
    trapped: !!trapped,
    preventMountAutoFocus: !!preventMountAutoFocus,
    preventUnmountAutoFocus: !!preventUnmountAutoFocus,
    paused: false,
    disposed: false,
    awaitingMountAutoFocus: false,
    mountRetryFrame: 0,
    mountRetryTimeouts: null,
    lastFocusedElement: null,
    previouslyFocusedElement: document.activeElement instanceof HTMLElement ? document.activeElement : null
  };

  const tryMountAutoFocusCandidate = () => focusFirst(removeLinks(getTabbableCandidates(scope.element)), true);

  const completeMountAutoFocusIfFocused = () => {
    const activeElement = document.activeElement;
    if (activeElement && containsPortalTarget(scope.element, activeElement) && activeElement !== scope.element) {
      scope.awaitingMountAutoFocus = false;
      cancelMountAutoFocusRetries(scope);
      return true;
    }

    return false;
  };

  const focusLastInsideScope = () => {
    const target = scope.lastFocusedElement && containsPortalTarget(scope.element, scope.lastFocusedElement)
      ? scope.lastFocusedElement
      : scope.element;

    const restore = () => {
      const activeElement = document.activeElement;
      if (!scope.paused && scope.trapped && (!activeElement || !containsPortalTarget(scope.element, activeElement))) {
        focusElement(target, true);
      }
    };

    focusElement(target, true);
    queueMicrotask(() => {
      if (scope.paused) return;
      restore();
      requestAnimationFrame(restore);
    });
  };

  const focusin = (event) => {
    if (scope.paused || !scope.trapped) {
      return;
    }

    const target = event.target;
    if (containsPortalTarget(scope.element, target)) {
      scope.lastFocusedElement = target;
    } else {
      focusLastInsideScope();
    }
  };

  const focusout = (event) => {
    if (scope.paused || !scope.trapped) {
      return;
    }

    const relatedTarget = event.relatedTarget;
    if (relatedTarget === null) {
      return;
    }

    if (!containsPortalTarget(scope.element, relatedTarget)) {
      focusLastInsideScope();
    }
  };

  const mutationObserver = new MutationObserver((mutations) => {
    if (scope.awaitingMountAutoFocus && !scope.paused) {
      for (const mutation of mutations) {
        if (mutation.addedNodes.length > 0 || mutation.type === "attributes") {
          tryMountAutoFocusCandidate();
          completeMountAutoFocusIfFocused();
          break;
        }
      }
    }

    if (scope.trapped && !scope.paused) {
      const focusedElement = document.activeElement;
      if (focusedElement !== document.body) {
        return;
      }

      for (const mutation of mutations) {
        if (mutation.removedNodes.length > 0) {
          focusElement(scope.element, false);
          break;
        }
      }
    }
  });

  const keydown = (event) => {
  if (event.isComposing || event.keyCode === 229) return;
    if (event.defaultPrevented || (!scope.loop && !scope.trapped) || scope.paused) {
      return;
    }

    const isTabKey = event.key === "Tab" && !event.altKey && !event.ctrlKey && !event.metaKey;
    const focusedElement = document.activeElement;

    if (!isTabKey || !focusedElement) {
      return;
    }

    const [first, last] = getTabbableEdges(scope.element);
    const hasTabbableElementsInside = first && last;

    if (!hasTabbableElementsInside) {
      if (focusedElement === scope.element) {
        event.preventDefault();
      }
      return;
    }

    if (!event.shiftKey && focusedElement === last) {
      event.preventDefault();
      if (scope.loop) {
        focusElement(first, true);
      }
    } else if (event.shiftKey && focusedElement === first) {
      event.preventDefault();
      if (scope.loop) {
        focusElement(last, true);
      }
    }
  };

  document.addEventListener("focusin", focusin);
  document.addEventListener("focusout", focusout);
  scope.element.addEventListener("keydown", keydown);
  mutationObserver.observe(scope.element, { attributes: true, attributeFilter: ["data-state", "hidden", "style"], childList: true, subtree: true });

  const handlers = { scope, focusin, focusout, keydown, mutationObserver };
  focusScopeHandlers.set(element, handlers);

  addFocusScopeToStack(scope);

  const previous = scope.previouslyFocusedElement;
  const hasFocusedCandidate = previous && containsPortalTarget(scope.element, previous);
  if (!hasFocusedCandidate) {
    const mountAutoFocusPrevented = invokeMountAutoFocus
      ? await invokeDotNetSafely(dotNetRef, "HandleMountAutoFocus", false)
      : false;
    if (focusScopeHandlers.get(element) !== handlers) {
      return;
    }

    if (!scope.paused && !scope.preventMountAutoFocus && !mountAutoFocusPrevented) {
      scope.awaitingMountAutoFocus = true;
      tryMountAutoFocusCandidate();
      if (document.activeElement === previous) {
        focusElement(scope.element, false);
      }

      if (completeMountAutoFocusIfFocused()) {
        return;
      }

      const retryMountAutoFocus = () => {
        if (focusScopeHandlers.get(element) !== handlers || scope.paused) {
          return;
        }

        if (completeMountAutoFocusIfFocused()) {
          return;
        }

        if (!tryMountAutoFocusCandidate() && (document.activeElement === previous || document.activeElement === document.body)) {
          focusElement(scope.element, false);
        }

        completeMountAutoFocusIfFocused();
      };

      scope.mountRetryFrame = requestAnimationFrame(retryMountAutoFocus);
      scope.mountRetryTimeouts = [
        setTimeout(retryMountAutoFocus, 0),
        setTimeout(retryMountAutoFocus, 50),
        setTimeout(retryMountAutoFocus, 100),
        setTimeout(retryMountAutoFocus, 250),
        setTimeout(retryMountAutoFocus, 500)
      ];
    }
  }
}

function cancelMountAutoFocusRetries(scope) {
  if (scope.mountRetryFrame) {
    cancelAnimationFrame(scope.mountRetryFrame);
    scope.mountRetryFrame = 0;
  }
  if (scope.mountRetryTimeouts) {
    for (const timeout of scope.mountRetryTimeouts) clearTimeout(timeout);
    scope.mountRetryTimeouts = null;
  }
}

export function updateFocusScope(element, loop, trapped, preventMountAutoFocus, preventUnmountAutoFocus) {
  const handlers = focusScopeHandlers.get(element);

  if (!handlers) {
    return;
  }

  handlers.scope.loop = !!loop;
  handlers.scope.trapped = !!trapped;
  handlers.scope.preventMountAutoFocus = !!preventMountAutoFocus;
  handlers.scope.preventUnmountAutoFocus = !!preventUnmountAutoFocus;
}

export function isFocusScopeSuperseded(element, registrationId) {
  element = focusScopeElements.get(registrationId) || element;
  const scope = focusScopeHandlers.get(element)?.scope;
  return !!scope && !!focusScopeStack[0] && focusScopeStack[0] !== scope;
}

export async function unregisterFocusScope(element, unmountAutoFocusPrevented = false, registrationId) {
  element = focusScopeElements.get(registrationId) || element;
  if (registrationId) focusScopeElements.delete(registrationId);
  const handlers = focusScopeHandlers.get(element);

  if (!handlers) {
    return;
  }

  document.removeEventListener("focusin", handlers.focusin);
  document.removeEventListener("focusout", handlers.focusout);
  element.removeEventListener("keydown", handlers.keydown);
  handlers.mutationObserver.disconnect();
  const { scope } = handlers;
  scope.paused = true;
  scope.disposed = true;
  cancelMountAutoFocusRetries(scope);
  focusScopeHandlers.delete(element);

  const ownerDocument = element.ownerDocument;
  const ownerWindow = ownerDocument.defaultView;
  const wasActive = focusScopeStack[0] === scope;
  if (!ownerWindow) {
    removeFocusScopeFromStack(scope);
    return;
  }
  ownerWindow.setTimeout(() => {
    // A newer scope may have opened during a Blazor render/interop turn.
    // An older scope must not reclaim focus or resume a disposed scope.
    const stillActive = wasActive && focusScopeStack[0] === scope;
    if (stillActive && !scope.preventUnmountAutoFocus && !unmountAutoFocusPrevented) {
      const target = scope.previouslyFocusedElement;
      focusElement(target?.isConnected ? target : ownerDocument.body, true);
    }
    removeFocusScopeFromStack(scope);
  }, 0);
}
