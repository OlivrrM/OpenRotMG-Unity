// Unity 5.4 WebGL transport. A handle belongs to one request or one socket.
// Cancelling a transfer cannot deliver late callbacks to the next world.
(function () {
  "use strict";
  const site = "https://openrotmg.org";
  const service = "https://game.openrotmg.org";
  const local = location.origin === "http://127.0.0.1:37851";
  const direct = location.origin === site;
  const available = (local || direct) && !!window.WebSocket && !!window.crypto &&
    !!window.crypto.getRandomValues && !!window.JSEncrypt && !!window.fetch;
  const limit = 1048576;
  const active = new Map();
  let serial = 0;

  function allocate() {
    const channel = { id: ++serial, queue: [], backlog: 0, failed: false };
    active.set(channel.id, channel);
    return channel;
  }
  function close(id) {
    const c = active.get(id);
    if (!c) return;
    active.delete(id);
    if (c.controller) c.controller.abort();
    if (c.socket) {
      c.socket.onopen = c.socket.onmessage = c.socket.onerror = c.socket.onclose = null;
      c.socket.close();
    }
  }
  function fail(c) {
    c.failed = true;
    if (c.socket) c.socket.close();
  }
  function queue(c, data) {
    if (c.failed || !active.has(c.id)) return;
    if (c.backlog + data.length > 8 * limit || c.queue.length >= 2048) return fail(c);
    c.backlog += data.length;
    c.queue.push(data);
  }

  function post(url, body) {
    if (!available || !url.startsWith(service + "/legacy-api/") || body.length > 32768) return 0;
    const path = url.slice(service.length);
    if (!/^\/legacy-api\/(native-char\/(list|delete|fame)|account\/(purchaseCharSlot|register|verify|sendVerifyEmail|changePassword|forgotPassword)|guild\/(listMembers|getBoard|setBoard))$/.test(path)) return 0;
    const c = allocate();
    c.controller = new AbortController();
    fetch(local ? path : url, {
      method: "POST", cache: "no-store", credentials: "omit", redirect: "error",
      headers: { "Content-Type": "application/x-www-form-urlencoded" },
      body: new Uint8Array(body), signal: c.controller.signal
    }).then(function (response) {
      if (!response.ok || Number(response.headers.get("Content-Length")) > 4*limit) throw Error();
      return response.arrayBuffer();
    }).then(function (bytes) {
      if (bytes.byteLength > 4*limit) throw Error();
      const reply = new Uint8Array(1 + bytes.byteLength);
      reply[0] = 1;
      reply.set(new Uint8Array(bytes), 1);
      queue(c, reply);
    }).catch(function () { fail(c); });
    return c.id;
  }

  function open() {
    if (!available) return 0;
    const c = allocate();
    let ws;
    try {
      ws = new WebSocket(local ? "ws://127.0.0.1:37851/game" : "wss://game.openrotmg.org/game");
    } catch (_) { close(c.id); return 0; }
    c.socket = ws;
    ws.binaryType = "arraybuffer";
    ws.onopen = function () {
      if (c.hello) { ws.send(c.hello); c.hello = null; }
    };
    ws.onerror = ws.onclose = function () { c.failed = true; };
    // An official WS message may contain several packets or a packet fragment.
    // Hold at most one incomplete frame and validate its length before allocation.
    const header = new Uint8Array(4);
    let used = 0, frame = null;
    ws.onmessage = function (event) {
      if (!(event.data instanceof ArrayBuffer) || event.data.byteLength > 8*limit) return fail(c);
      const data = new Uint8Array(event.data);
      for (let pos = 0; pos < data.length && !c.failed;) {
        if (!frame) {
          const n = Math.min(4 - used, data.length - pos);
          header.set(data.subarray(pos, pos+n), used);
          used += n; pos += n;
          if (used < 4) return;
          const length = new DataView(header.buffer).getUint32(0);
          if (length < 5 || length > limit) return fail(c);
          frame = new Uint8Array(length);
          frame.set(header);
        }
        const n = Math.min(frame.length - used, data.length - pos);
        frame.set(data.subarray(pos, pos+n), used);
        used += n; pos += n;
        if (used === frame.length) { queue(c,frame); frame = null; used = 0; }
      }
    };
    return c.id;
  }

  window.realmBridge = {
    available, open, post, close,
    seal: function (key, value) {
      if (!available) return "";
      try {
        const rsa = new window.JSEncrypt();
        rsa.setPublicKey(key);
        return rsa.encrypt(value);
      } catch (_) { return ""; }
    },
    send: function (id, data) {
      const c = active.get(id);
      if (!c || c.failed || !c.socket || data.length < 5 || data.length > limit) return 0;
      const ws = c.socket;
      if (ws.readyState === WebSocket.CONNECTING && !c.hello) {
        c.hello = new Uint8Array(data);
        return 1;
      }
      if (ws.readyState !== WebSocket.OPEN || ws.bufferedAmount > 4*limit) return 0;
      try { ws.send(data); return 1; } catch (_) { return 0; }
    },
    length: function (id) {
      const c = active.get(id);
      return !c ? -1 : c.queue.length ? c.queue[0].length : c.failed ? -1 : 0;
    },
    read: function (id, target) {
      const c = active.get(id);
      if (!c || !c.queue.length || target.length !== c.queue[0].length) return 0;
      target.set(c.queue.shift());
      c.backlog -= target.length;
      return 1;
    }
  };
  window.addEventListener("pagehide", function () { active.forEach(c => close(c.id)); });
  const mode = document.getElementById("mode");
  const help = document.getElementById("online-info");
  window.onlineHelp = function () {
    if (!help.open) help.showModal();
  };
  mode.onclick = window.onlineHelp;
  document.getElementById("close-info").onclick = () => help.close();
  help.onclose = () => document.getElementById("canvas").focus();
  if (available) {
    mode.textContent = "Online & solo";
    mode.title = "Choose Play for the official realms";
    document.getElementById("setup").hidden = true;
    document.getElementById("connected").hidden = false;
    document.getElementById("local-only").hidden = !local;
  }
})();
