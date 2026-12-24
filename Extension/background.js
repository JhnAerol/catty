const WS_URL = "ws://127.0.0.1:47321/";
let socket = null;
let reconnectTimer = null;

function connect() {
  if (socket && (socket.readyState === WebSocket.OPEN || socket.readyState === WebSocket.CONNECTING)) {
    return;
  }

  try {
    socket = new WebSocket(WS_URL);
  } catch {
    scheduleReconnect();
    return;
  }

  socket.addEventListener("open", () => {
    reportActiveTab("tab_active");
  });

  socket.addEventListener("message", async (event) => {
    try {
      const msg = JSON.parse(event.data);
      if (msg.type === "close_tab" && typeof msg.tabId === "number") {
        await chrome.tabs.remove(msg.tabId);
      }
    } catch {
      // Tab may already be closed by the user.
    }
  });

  socket.addEventListener("close", () => {
    socket = null;
    scheduleReconnect();
  });

  socket.addEventListener("error", () => {
    try { socket?.close(); } catch { }
  });
}

function scheduleReconnect() {
  if (reconnectTimer) return;
  reconnectTimer = setTimeout(() => {
    reconnectTimer = null;
    connect();
  }, 3000);
}

async function reportTab(tab, type) {
  if (!socket || socket.readyState !== WebSocket.OPEN) {
    connect();
    return;
  }
  if (!tab || typeof tab.id !== "number") return;

  let tabXFraction = 0.5;
  try {
    const tabsInWindow = await chrome.tabs.query({ windowId: tab.windowId });
    if (tabsInWindow.length > 0) {
      tabXFraction = Math.min(0.92, Math.max(0.08, (tab.index + 0.5) / tabsInWindow.length));
    }
  } catch {
    // Keep default center fraction.
  }

  try {
    socket.send(JSON.stringify({
      type,
      tabId: tab.id,
      windowId: tab.windowId ?? 0,
      url: tab.url || tab.pendingUrl || "",
      title: tab.title || "",
      tabXFraction,
      active: !!tab.active
    }));
  } catch {
    // Will reconnect on next event.
  }
}

async function reportActiveTab(type) {
  try {
    const [tab] = await chrome.tabs.query({ active: true, lastFocusedWindow: true });
    if (tab) {
      await reportTab(tab, type);
    }
  } catch {
    // Ignore transient query errors.
  }
}

chrome.tabs.onActivated.addListener(async (info) => {
  try {
    const tab = await chrome.tabs.get(info.tabId);
    await reportTab(tab, "tab_active");
  } catch { }
});

chrome.tabs.onUpdated.addListener(async (tabId, changeInfo, tab) => {
  if (!tab.active) return;
  if (changeInfo.url || changeInfo.title || changeInfo.status === "complete") {
    await reportTab(tab, "tab_updated");
  }
});

chrome.windows.onFocusChanged.addListener((windowId) => {
  if (windowId !== chrome.windows.WINDOW_ID_NONE) {
    reportActiveTab("tab_active");
  }
});

// Keep the MV3 service worker periodically waking to reconnect if Catty starts later.
chrome.alarms.create("catty-keepalive", { periodInMinutes: 0.5 });
chrome.alarms.onAlarm.addListener((alarm) => {
  if (alarm.name === "catty-keepalive") {
    if (!socket || socket.readyState !== WebSocket.OPEN) {
      connect();
    } else {
      reportActiveTab("tab_active");
    }
  }
});

connect();
