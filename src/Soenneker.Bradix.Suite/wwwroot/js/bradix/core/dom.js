const booleanAttributeNames = {
  __proto__: null,
  bradixPreventEnter: "data-bradix-prevent-enter",
  bradixSpaceClick: "data-bradix-space-click",
  bradixRovingClickOnFocus: "data-bradix-roving-click-on-focus",
  bradixPreventNonprimaryMousedown: "data-bradix-prevent-nonprimary-mousedown",
  bradixPreventMousedownWhenDisabled: "data-bradix-prevent-mousedown-when-disabled",
  bradixRovingLoop: "data-bradix-roving-loop"
};

export function getAncestorIds(element) {
  const ids = [];
  let current = element;

  while (current instanceof HTMLElement) {
    if (current.id) {
      ids.push(current.id);
    }

    current = current.parentElement;
  }

  return ids;
}

export function readBooleanDataAttribute(element, name) {
  const value = element.getAttribute(booleanAttributeNames[name] ?? `data-${toKebabCase(name)}`);
  return value !== null && value !== "false";
}

export function toKebabCase(value) {
  return value.replace(/[A-Z]/g, (match) => `-${match.toLowerCase()}`);
}

export function cssEscape(value) {
  if (typeof CSS !== "undefined" && typeof CSS.escape === "function") {
    return CSS.escape(value);
  }

  return String(value).replace(/["\\]/g, "\\$&");
}

export function getTextContent(element) {
  if (!element) {
    return "";
  }

  return (element.textContent || "").trim();
}

const textObservers = new WeakMap();
const simpleExclusionSelector = /^(?:\.[\w-]+|#[\w-]+|\[[\w-]+(?:=(?:"[^"\\]*"|'[^'\\]*'|[\w-]+))?\])$/;

export function observeTextContent(element, receiver, excludeSelector) {
  unobserveTextContent(element);
  let text = getTextContentExcluding(element, excludeSelector);
  if (!element) return text;

  const observer = new MutationObserver(() => {
    const nextText = getTextContentExcluding(element, excludeSelector);
    if (nextText === text) return;
    text = nextText;
    // The element or circuit may be disposed while a notification is in flight.
    receiver.invokeMethodAsync("OnTextContentChanged", text).catch(() => {});
  });
  observer.observe(element, { childList: true, subtree: true, characterData: true });
  textObservers.set(element, observer);
  return text;
}

export function unobserveTextContent(element) {
  textObservers.get(element)?.disconnect();
  textObservers.delete(element);
}

export function getTextContentExcluding(element, excludeSelector) {
  if (!element) {
    return "";
  }

  if (!excludeSelector) return getTextContent(element);

  // Complex selectors can depend on ancestors or DOM state. Preserve the detached
  // clone semantics for those; tooltip exclusion uses a simple attribute selector.
  if (!simpleExclusionSelector.test(excludeSelector)) {
    const clone = element.cloneNode(true);
    for (const node of clone.querySelectorAll(excludeSelector)) node.remove();
    return (clone.textContent || "").trim();
  }

  const excludedElements = element.querySelectorAll(excludeSelector);
  if (excludedElements.length === 0) return getTextContent(element);
  const excluded = new Set(excludedElements);

  // Reject entire excluded subtrees without cloning controls, IDs, or custom elements.
  const walker = element.ownerDocument.createTreeWalker(
    element,
    NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT | NodeFilter.SHOW_CDATA_SECTION,
    {
      acceptNode(node) {
        if (node.nodeType === Node.ELEMENT_NODE)
          return excluded.has(node) ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_SKIP;
        return NodeFilter.FILTER_ACCEPT;
      }
    });
  const parts = [];
  while (walker.nextNode()) parts.push(walker.currentNode.nodeValue);
  return parts.join("").trim();
}

// Portaled popups are connected to their triggers through aria-controls.
export function containsOverlay(parent, child) {
  if (parent.contains(child)) return true;
  if (child.contains(parent)) return false;
  for (const trigger of parent.querySelectorAll?.("[aria-haspopup][aria-controls]") ?? []) {
    const content = parent.ownerDocument.getElementById(trigger.getAttribute("aria-controls"));
    if (content && child.contains(content)) return true;
  }
  return false;
}
