import test from 'node:test';
import assert from 'node:assert/strict';

const posted = [];
const messageListeners = [];
globalThis.window = {
  chrome: {
    webview: {
      postMessage: (raw) => posted.push(raw),
      addEventListener: (name, callback) => {
        if (name === 'message') messageListeners.push(callback);
      },
    },
  },
};

const bridge = await import('../src/bridge.js');

test('the WebView2 message channel is attached once and actions are JSON envelopes', () => {
  assert.equal(messageListeners.length, 1);
  const unsubscribe = bridge.subscribeFrames(() => {});
  bridge.subscribeState(() => {});
  assert.equal(messageListeners.length, 1);
  unsubscribe();

  bridge.sendAction('primary');
  bridge.sendAction('setCount', { value: 3 });
  assert.deepEqual(posted.map((raw) => JSON.parse(raw)), [
    { type: 'action', action: 'primary' },
    { type: 'action', action: 'setCount', value: 3 },
  ]);
  posted.length = 0;
});

test('state messages reach current and late subscribers; malformed messages are ignored', () => {
  const seen = [];
  const off = bridge.subscribeState((state) => seen.push(state));
  assert.equal(seen.length, 0);
  messageListeners[0]({ data: JSON.stringify({ type: 'state', phase: 'idle' }) });
  assert.deepEqual(seen, [{ type: 'state', phase: 'idle' }]);

  const late = [];
  const offLate = bridge.subscribeState((state) => late.push(state));
  assert.equal(late.length, 1);
  messageListeners[0]({ data: 'not json' });
  messageListeners[0]({ data: 'null' });
  messageListeners[0]({ data: JSON.stringify({ type: 'ping' }) });
  messageListeners[0]({ data: JSON.stringify({ type: 'frame' }) });
  assert.equal(seen.length, 1);

  off();
  offLate();
  messageListeners[0]({ data: JSON.stringify({ type: 'state', phase: 'revealed' }) });
  assert.equal(seen.length, 1);
  assert.equal(late.length, 1);
});

test('frame messages are published only to active frame subscribers', () => {
  const first = [];
  const second = [];
  const offFirst = bridge.subscribeFrames((frame) => first.push(frame));
  const offSecond = bridge.subscribeFrames((frame) => second.push(frame));
  messageListeners[0]({ data: JSON.stringify({ type: 'frame', time: 120, tiles: [] }) });
  assert.equal(first.length, 1);
  assert.equal(second.length, 1);
  offFirst();
  bridge.publishFrame({ type: 'frame', time: 240, tiles: [] });
  assert.equal(first.length, 1);
  assert.equal(second.length, 2);
  offSecond();
});
