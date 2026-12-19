mergeInto(LibraryManager.library, {
  VakaWs_Create: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    var root = typeof globalThis !== "undefined" ? globalThis : window;
    if (!root.__vakaSockets) {
      root.__vakaSockets = {};
      root.__vakaNextId = 1;
    }
    var id = root.__vakaNextId++;
    var state = {
      ws: null,
      status: 0, // 0=connecting, 1=open, 2=closed
      queue: [],
      closeReason: ""
    };
    root.__vakaSockets[id] = state;
    try {
      var ws = new WebSocket(url);
      state.ws = ws;
      ws.onopen = function () {
        state.status = 1;
      };
      ws.onmessage = function (ev) {
        if (typeof ev.data === "string") {
          state.queue.push(ev.data);
        }
      };
      ws.onerror = function () {
        state.closeReason = "WebSocket connection error";
      };
      ws.onclose = function (ev) {
        state.status = 2;
        if (!state.closeReason) {
          state.closeReason = "Closed (" + ev.code + ")";
        }
      };
    } catch (e) {
      state.status = 2;
      state.closeReason = e ? e.toString() : "Exception";
    }
    return id;
  },

  VakaWs_GetStatus: function (id) {
    var root = typeof globalThis !== "undefined" ? globalThis : window;
    if (!root.__vakaSockets || !root.__vakaSockets[id]) return 2;
    return root.__vakaSockets[id].status;
  },

  VakaWs_Send: function (id, msgPtr) {
    var root = typeof globalThis !== "undefined" ? globalThis : window;
    if (!root.__vakaSockets || !root.__vakaSockets[id]) return 0;
    var st = root.__vakaSockets[id];
    if (st.status !== 1 || !st.ws) return 0;
    try {
      st.ws.send(UTF8ToString(msgPtr));
      return 1;
    } catch (e) {
      return 0;
    }
  },

  VakaWs_PollMessage: function (id) {
    var root = typeof globalThis !== "undefined" ? globalThis : window;
    if (!root.__vakaSockets || !root.__vakaSockets[id]) return null;
    var st = root.__vakaSockets[id];
    if (st.queue.length === 0) return null;
    var msg = st.queue.shift();
    var len = lengthBytesUTF8(msg) + 1;
    var buf = _malloc(len);
    stringToUTF8(msg, buf, len);
    return buf;
  },

  VakaWs_Close: function (id) {
    var root = typeof globalThis !== "undefined" ? globalThis : window;
    if (!root.__vakaSockets || !root.__vakaSockets[id]) return;
    var st = root.__vakaSockets[id];
    try {
      if (st.ws) st.ws.close();
    } catch (e) {}
    delete root.__vakaSockets[id];
  }
});
