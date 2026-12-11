mergeInto(LibraryManager.library, {
  SaSocketOpen: function (urlPointer) {
    var url = UTF8ToString(urlPointer);
    if (!window.__saSockets) {
      window.__saSockets = {};
      window.__saNextSocket = 1;
    }
    var id = window.__saNextSocket++;
    var entry = { ws: null, queue: [], state: 0, reason: "", timer: null, heartbeat: 900000 };
    window.__saSockets[id] = entry;
    try {
      entry.ws = new WebSocket(url);
    } catch (error) {
      entry.state = 3;
      entry.reason = String(error);
      return id;
    }
    entry.ws.onopen = function () {
      entry.state = 1;
      entry.timer = setInterval(function () {
        if (entry.ws && entry.ws.readyState === 1) {
          entry.ws.send(JSON.stringify({ topic: "phoenix", event: "heartbeat", payload: {}, ref: String(entry.heartbeat++) }));
        }
      }, 20000);
    };
    entry.ws.onmessage = function (event) {
      if (typeof event.data === "string") {
        entry.queue.push(event.data);
      }
    };
    entry.ws.onerror = function () {
      if (!entry.reason) {
        entry.reason = "Could not reach the server (check your internet connection)";
      }
    };
    entry.ws.onclose = function (event) {
      entry.state = 3;
      if (event.reason) {
        entry.reason = event.reason;
      } else if (!entry.reason) {
        entry.reason = "Connection closed (" + event.code + ")";
      }
      if (entry.timer) {
        clearInterval(entry.timer);
        entry.timer = null;
      }
    };
    return id;
  },

  SaSocketState: function (id) {
    var entry = window.__saSockets && window.__saSockets[id];
    if (!entry) {
      return 3;
    }
    return entry.state;
  },

  SaSocketSend: function (id, textPointer) {
    var entry = window.__saSockets && window.__saSockets[id];
    if (entry && entry.ws && entry.ws.readyState === 1) {
      entry.ws.send(UTF8ToString(textPointer));
    }
  },

  SaSocketReceive: function (id) {
    var entry = window.__saSockets && window.__saSockets[id];
    var text = "";
    if (entry && entry.queue.length > 0) {
      text = entry.queue.shift();
    }
    var size = lengthBytesUTF8(text) + 1;
    var buffer = _malloc(size);
    stringToUTF8(text, buffer, size);
    return buffer;
  },

  SaSocketReason: function (id) {
    var entry = window.__saSockets && window.__saSockets[id];
    var text = "";
    if (entry) {
      text = entry.reason || "";
    }
    var size = lengthBytesUTF8(text) + 1;
    var buffer = _malloc(size);
    stringToUTF8(text, buffer, size);
    return buffer;
  },

  SaSocketClose: function (id) {
    var entry = window.__saSockets && window.__saSockets[id];
    if (!entry) {
      return;
    }
    if (entry.timer) {
      clearInterval(entry.timer);
    }
    try {
      if (entry.ws) {
        entry.ws.close();
      }
    } catch (error) {
    }
    delete window.__saSockets[id];
  },

  SaUrlParameter: function (namePointer) {
    var name = UTF8ToString(namePointer);
    var value = "";
    try {
      value = new URLSearchParams(window.location.search).get(name) || "";
    } catch (error) {
    }
    var size = lengthBytesUTF8(value) + 1;
    var buffer = _malloc(size);
    stringToUTF8(value, buffer, size);
    return buffer;
  }
});
