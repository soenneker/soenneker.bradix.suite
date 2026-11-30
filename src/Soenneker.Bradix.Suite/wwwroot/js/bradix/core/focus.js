const tabbableFilter = {
    acceptNode: (node) => {
      const isHiddenInput = node.tagName === "INPUT" && node.type === "hidden";
      if (node.closest("[inert], [hidden]")) {
        return NodeFilter.FILTER_REJECT;
      }
      if (node.matches(":disabled") || isHiddenInput || node.hasAttribute("data-radix-focus-guard")) {
        return NodeFilter.FILTER_SKIP;
      }

      return node.tabIndex >= 0 ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_SKIP;
    }
  };

export function arrayRemove(array, item) {
  const next = [...array];
  const index = next.indexOf(item);
  if (index >= 0) {
    next.splice(index, 1);
  }
  return next;
}

export function getTabbableCandidates(container) {
  const nodes = [];
  const walker = document.createTreeWalker(container, NodeFilter.SHOW_ELEMENT, tabbableFilter);

  while (walker.nextNode()) {
    nodes.push(walker.currentNode);
  }

  return nodes;
}

// Positive tab indices precede zero; equal indices keep their DOM order.
export function getAdjacentTabTarget(trigger, backward) {
  const doc = trigger.ownerDocument;
  const root = doc.body;
  if (trigger === root || !root.contains(trigger) ||
      tabbableFilter.acceptNode(trigger) !== NodeFilter.FILTER_ACCEPT || !isVisibleTabTarget(trigger)) return null;

  const walker = doc.createTreeWalker(root, NodeFilter.SHOW_ELEMENT, tabbableFilter);
  const triggerRank = trigger.tabIndex || Infinity;
  walker.currentNode = trigger;
  for (let node = backward ? walker.previousNode() : walker.nextNode();
       node && node !== root; node = backward ? walker.previousNode() : walker.nextNode()) {
    if ((node.tabIndex || Infinity) === triggerRank && isVisibleTabTarget(node)) return node;
  }

  // Crossing a tabindex boundary can jump to either side of the trigger in DOM order.
  walker.currentNode = root;
  let target = null;
  let targetRank = backward ? -Infinity : Infinity;
  for (let node; (node = walker.nextNode());) {
    const rank = node.tabIndex || Infinity;
    const closer = backward
      ? rank < triggerRank && rank >= targetRank
      : rank > triggerRank && (!target || rank < targetRank);
    if (closer && isVisibleTabTarget(node)) {
      target = node;
      targetRank = rank;
    }
  }
  return target;
}

function isVisibleTabTarget(element) {
  return element.getClientRects().length > 0 && getComputedStyle(element).visibility !== "hidden";
}

function isHidden(node, upTo) {
  if (getComputedStyle(node).visibility === "hidden") {
    return true;
  }

  while (node) {
    if (upTo && node === upTo) {
      return false;
    }

    if (getComputedStyle(node).display === "none") {
      return true;
    }

    node = node.parentElement;
  }

  return false;
}

export function getTabbableEdges(container) {
  const walker = document.createTreeWalker(container, NodeFilter.SHOW_ELEMENT, tabbableFilter);
  let first;
  while ((first = walker.nextNode())) {
    if (!isHidden(first, container)) break;
  }
  if (!first) return [null, null];

  // Walk directly to the final accepted descendant. Large menus and dialogs
  // need only their edges, not an array containing every focusable control.
  walker.currentNode = container;
  let last = walker.lastChild();
  while (walker.lastChild()) last = walker.currentNode;
  while (last && last !== first && isHidden(last, container)) last = walker.previousNode();
  return [first, last];
}

export function focusElement(element, select) {
  if (!element || typeof element.focus !== "function") {
    return;
  }

  const previous = document.activeElement;
  element.focus({ preventScroll: true });

  if (select && element !== previous && element instanceof HTMLInputElement && typeof element.select === "function") {
    element.select();
  }
}

export function focusFirst(candidates, select, startIndex = 0, step = 1) {
  const previous = document.activeElement;
  for (let index = startIndex; index >= 0 && index < candidates.length; index += step) {
    const candidate = candidates[index];
    focusElement(candidate, select);
    if (document.activeElement !== previous) {
      return true;
    }
  }

  return false;
}

export function removeLinks(items) {
  let writeIndex = 0;
  for (let index = 0; index < items.length; index++) {
    const item = items[index];
    if (item.tagName !== "A") {
      items[writeIndex++] = item;
    }
  }

  items.length = writeIndex;
  return items;
}
