import { test } from 'node:test';
import assert from 'node:assert/strict';
import { registerSelectContentKeyboard, unregisterSelectContentKeyboard } from '../../src/Soenneker.Bradix.Suite/wwwroot/js/bradix/select.js';

for (const backward of [false, true]) {
  test(`Tab commits the browser's current option (backward=${backward})`, () => {
    globalThis.HTMLElement = class {};
    globalThis.MutationObserver = class { observe() {} disconnect() {} };
    const option = new HTMLElement();
    option.closest = () => option;
    option.getAttribute = name => name === 'data-value' ? 'banana' : null;
    globalThis.document = { activeElement: option };
    const listeners = new Map(), calls = [];
    const content = {
      contains: element => element === option,
      querySelectorAll: () => [option],
      addEventListener: (name, handler) => listeners.set(name, handler),
      removeEventListener: name => listeners.delete(name)
    };
    registerSelectContentKeyboard(content, { invokeMethodAsync: (...args) => { calls.push(args); return Promise.resolve(); } });
    const event = { target: content, key: 'Tab', shiftKey: backward, preventDefault() { this.prevented = true; }, stopPropagation() {}, stopImmediatePropagation() {} };
    listeners.get('keydown')(event);
    assert.equal(event.prevented, true);
    assert.deepEqual(calls, [['HandleContentTab', 'banana', backward]]);
    unregisterSelectContentKeyboard(content);
    assert.equal(listeners.size, 0);
  });
}

test('keyboard navigation prioritizes focus over highlight and checked state', () => {
  globalThis.HTMLElement = class {};
  globalThis.MutationObserver = class { observe() {} disconnect() {} };
  globalThis.document = { activeElement: null };
  const options = ['apple', 'banana', 'berry', 'cherry'].map(value => {
    const attributes = new Map([['data-value', value]]);
    const option = Object.assign(new HTMLElement(), {
      textContent: value,
      getAttribute: key => attributes.get(key),
      hasAttribute: key => attributes.has(key),
      setAttribute: (key, val) => attributes.set(key, val),
      removeAttribute: key => attributes.delete(key),
      closest: () => option,
      focus: () => { document.activeElement = option; },
      scrollIntoView() {}
    });
    return option;
  });
  options[0].setAttribute('data-state', 'checked');
  options[1].setAttribute('data-highlighted', '');
  let keydown;
  const content = {
    contains: option => options.includes(option),
    querySelectorAll: selector => selector.includes('data-highlighted')
      ? options.filter(option => option.hasAttribute('data-highlighted')) : options,
    addEventListener: (_, handler) => { keydown = handler; },
    removeEventListener() {}
  };
  const press = key => keydown({ target: content, key, preventDefault() {}, stopPropagation() {} });
  registerSelectContentKeyboard(content, { invokeMethodAsync: async () => {} });
  try {
    press('ArrowDown');
    assert.equal(document.activeElement, options[2]);
    document.activeElement = options[3];
    press('ArrowUp');
    assert.equal(document.activeElement, options[2]);
    press('Home');
    assert.equal(document.activeElement, options[0]);
    press('b');
    assert.equal(document.activeElement, options[1]);
    press('b');
    assert.equal(document.activeElement, options[2]);
    press('End');
    assert.equal(document.activeElement, options[3]);
  } finally {
    unregisterSelectContentKeyboard(content);
  }
});
