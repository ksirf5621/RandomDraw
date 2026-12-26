// Small, explicit bridge to the C# host. C# owns the RNG, session and persistence;
// this side only sends intents and renders the state snapshots it receives.

const frameListeners = new Set();
const stateListeners = new Set();
let latestState = null;
let messageChannelAttached = false;

function dispatchHostMessage(raw) {
  let message = raw;
  if (typeof raw === 'string') {
    try {
      message = JSON.parse(raw);
    } catch {
      return;
    }
  }
  if (!message || typeof message !== 'object') return;
  if (message.type === 'frame') {
    publishFrame(message);
  } else if (message.type === 'state') {
    latestState = message;
    for (const listener of stateListeners) listener(latestState);
  }
}

function attachMessageChannel() {
  const webview = window.chrome?.webview;
  if (messageChannelAttached || !webview?.addEventListener) return;
  webview.addEventListener('message', (event) => dispatchHostMessage(event.data));
  messageChannelAttached = true;
}

attachMessageChannel();

export function post(message) {
  const webview = window.chrome?.webview;
  if (!webview) return;
  webview.postMessage(JSON.stringify(message));
}

export function sendAction(action, detail = {}) {
  post({ type: 'action', action, ...detail });
}

export function subscribeFrames(listener) {
  attachMessageChannel();
  frameListeners.add(listener);
  return () => frameListeners.delete(listener);
}

export function publishFrame(frame) {
  for (const listener of frameListeners) listener(frame);
}

export function subscribeState(listener) {
  attachMessageChannel();
  stateListeners.add(listener);
  if (latestState) listener(latestState);
  return () => stateListeners.delete(listener);
}
