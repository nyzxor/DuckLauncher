// Duck Launcher: how many launchers are open right now.
//
// An open launcher keeps one WebSocket to /online and only ever says "ping" (every 45 s). Cloudflare answers
// "pong" itself, without waking this counter. The count is the number of open sockets: no code, id or name is
// sent or kept, and nothing about the requests is stored or logged (observability is off in wrangler.jsonc).
// Each socket holds only the time it opened, to drop the ones that went quiet.
//
//   GET /online  as a WebSocket  ->  {"online": N} at once and at every change; "ping" -> "pong"
//   GET /online  plain           ->  {"online": N}

import { DurableObject } from "cloudflare:workers";

const MAX_SOCKETS = 20000;   // a cap against junk
const SETTLE_MS = 1000;      // changes within this time go out as one update

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    if (url.pathname === "/") {
      return new Response("Duck Launcher: contador de launchers abertos. GET /online\n", {
        headers: { "content-type": "text/plain; charset=utf-8" },
      });
    }
    if (url.pathname !== "/online") return new Response("not found\n", { status: 404 });
    if (request.method !== "GET") return new Response(null, { status: 405, headers: { allow: "GET" } });
    return env.ONLINE.get(env.ONLINE.idFromName("all")).fetch(request);
  },
};

// One object for the whole world. It sleeps between changes; the open sockets stay open while it does.
export class Online extends DurableObject {
  constructor(ctx, env) {
    super(ctx, env);
    // how long a socket may go without a ping, and how often to look for those (seconds; vars only for tests)
    this.quietMs = Number(env.QUIET_SECONDS || 150) * 1000;
    this.sweepMs = Number(env.SWEEP_SECONDS || 120) * 1000;
    ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair("ping", "pong"));
    // the first version of the counter kept hashed codes here; nothing is kept now
    ctx.storage.sql.exec("DROP TABLE IF EXISTS seen");
    this.timer = null;
    this.sent = -1;
  }

  async fetch(request) {
    if ((request.headers.get("upgrade") || "").toLowerCase() !== "websocket") {
      return new Response(JSON.stringify({ online: this.count() }), {
        headers: { "content-type": "application/json; charset=utf-8", "cache-control": "no-store", "access-control-allow-origin": "*" },
      });
    }
    if (this.ctx.getWebSockets().length >= MAX_SOCKETS) return new Response("full\n", { status: 503 });
    const [client, server] = Object.values(new WebSocketPair());
    this.ctx.acceptWebSocket(server);
    server.serializeAttachment({ opened: Date.now() });
    server.send(JSON.stringify({ online: this.count() }));
    this.soon();
    await this.keepSweeping();
    return new Response(null, { status: 101, webSocket: client });
  }

  // Launchers only ping, and that is answered without coming here.
  async webSocketMessage() {}

  async webSocketClose(ws) {
    try { ws.close(1000, "bye"); } catch { /* already closed */ }
    this.soon();
  }

  async webSocketError() {
    this.soon();
  }

  // While anyone is connected: drop the quiet sockets and tell the rest.
  async alarm() {
    this.broadcast();
    if (this.count() > 0) await this.ctx.storage.setAlarm(Date.now() + this.sweepMs);
  }

  // Open sockets that pinged (or opened) recently. The quiet ones are closed here.
  count() {
    const now = Date.now();
    let n = 0;
    for (const ws of this.ctx.getWebSockets()) {
      if (ws.readyState !== WebSocket.OPEN) continue;
      const opened = (ws.deserializeAttachment() || {}).opened || 0;
      const pinged = this.ctx.getWebSocketAutoResponseTimestamp(ws);
      if (now - Math.max(opened, pinged ? pinged.getTime() : 0) > this.quietMs) {
        try { ws.close(4000, "quiet"); } catch { /* already closed */ }
        continue;
      }
      n++;
    }
    return n;
  }

  soon() {
    if (this.timer) return;
    this.timer = setTimeout(() => { this.timer = null; this.broadcast(); }, SETTLE_MS);
  }

  broadcast() {
    const online = this.count();
    if (online === this.sent) return;
    this.sent = online;
    const message = JSON.stringify({ online });
    for (const ws of this.ctx.getWebSockets()) {
      if (ws.readyState === WebSocket.OPEN) {
        try { ws.send(message); } catch { /* closing */ }
      }
    }
  }

  async keepSweeping() {
    if ((await this.ctx.storage.getAlarm()) === null) await this.ctx.storage.setAlarm(Date.now() + this.sweepMs);
  }
}
