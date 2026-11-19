import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import { createCanvas, CanvasError, joinSession } from "@github/copilot-sdk/extension";
import { PAGE } from "./page.mjs";
import * as store from "./store.mjs";
import * as dev from "./dev.mjs";

const BOARD_FILE = path.resolve(process.cwd(), "docs", "feature-board.json");
const instances = new Map();
let session;

const log = (m) => session?.log?.(m);

const PROMPTS = {
  refine: (f) =>
    `Refine the feature card "${f.title}" (id ${f.id}) on the AppKeys feature board. Follow the Feature workflow in .github/copilot-instructions.md: inspect the relevant code, propose a direction with a recommendation, ask grouped numbered questions, and record only agreed decisions in the card. Do not implement anything.`,
  build: (f) =>
    `Build the feature card "${f.title}" (id ${f.id}) on the AppKeys feature board. Follow the Feature workflow in .github/copilot-instructions.md: confirm the branch, move the card to in-progress before changing code, tick plan steps as you go, and move it to review when done. If the card has no agreed spec or plan, tell me and stop.`,
};

function wrap(fn) {
  try {
    return fn();
  } catch (e) {
    if (e instanceof store.StoreError) throw new CanvasError(e.code, e.message);
    throw new CanvasError("storage-error", e.message);
  }
}

function broadcast(inst) {
  for (const res of inst.clients) res.write("data: change\n\n");
}

function readBody(req) {
  return new Promise((resolve, reject) => {
    let size = 0;
    const chunks = [];
    req.on("data", (c) => {
      size += c.length;
      if (size > 64 * 1024) {
        reject(new store.StoreError("invalid", "Request too large."));
        req.destroy();
      } else chunks.push(c);
    });
    req.on("end", () => {
      try {
        resolve(chunks.length ? JSON.parse(Buffer.concat(chunks).toString("utf8")) : {});
      } catch {
        reject(new store.StoreError("invalid", "Body must be valid JSON."));
      }
    });
    req.on("error", reject);
  });
}

function startServer(inst) {
  const server = http.createServer(async (req, res) => {
    const send = (code, body, type = "application/json") => {
      res.writeHead(code, { "content-type": type, "cache-control": "no-store" });
      res.end(type === "application/json" ? JSON.stringify(body) : body);
    };
    try {
      const url = new URL(req.url, "http://127.0.0.1");
      if (req.method !== "GET" && req.headers.origin && new URL(req.headers.origin).host !== req.headers.host) {
        return send(403, { error: "Cross-origin request rejected." });
      }
      if (req.method === "GET" && url.pathname === "/") return send(200, PAGE, "text/html; charset=utf-8");
      if (req.method === "GET" && url.pathname === "/events") {
        res.writeHead(200, { "content-type": "text/event-stream", "cache-control": "no-store", connection: "keep-alive" });
        res.write("retry: 2000\n\n");
        inst.clients.add(res);
        req.on("close", () => inst.clients.delete(res));
        return;
      }
      if (req.method === "GET" && url.pathname === "/api/board") return send(200, store.load(BOARD_FILE));
      if (req.method === "POST" && url.pathname === "/api/features") {
        return send(200, store.addFeature(BOARD_FILE, await readBody(req)));
      }
      if (req.method === "GET" && url.pathname === "/api/version") return send(200, { version: dev.version(), built: dev.builtVersions() });
      if (req.method === "POST" && url.pathname === "/api/installer") {
        return send(200, await dev.installer((await readBody(req)).version));
      }
      if (req.method === "POST" && (url.pathname === "/api/build" || url.pathname === "/api/run")) {
        return send(200, await (url.pathname === "/api/build" ? dev.build() : dev.run()));
      }
      const m = /^\/api\/features\/([\w-]+)$/.exec(url.pathname);
      if (m && req.method === "PUT") return send(200, store.updateFeature(BOARD_FILE, m[1], await readBody(req), "user"));
      if (m && req.method === "DELETE") {
        store.removeFeature(BOARD_FILE, m[1], "user");
        return send(200, { ok: true });
      }
      const ask = /^\/api\/features\/([\w-]+)\/(refine|build)$/.exec(url.pathname);
      if (ask && req.method === "POST") {
        const f = store.load(BOARD_FILE).features.find((x) => x.id === ask[1]);
        if (!f) return send(404, { error: "Card not found." });
        if (!session) return send(500, { error: "Session not ready." });
        await session.send({ prompt: PROMPTS[ask[2]](f) });
        return send(200, { ok: true });
      }
      send(404, { error: "Not found." });
    } catch (e) {
      const known = e instanceof store.StoreError;
      if (!known) log(`feature-board request failed: ${e.message}`);
      send(known ? (e.code === "not-found" ? 404 : 400) : 500, { error: e.message });
    }
  });
  return new Promise((resolve, reject) => {
    server.once("error", reject);
    server.listen(0, "127.0.0.1", () => {
      inst.server = server;
      inst.url = `http://127.0.0.1:${server.address().port}/`;
      resolve();
    });
  });
}

function stop(inst) {
  fs.unwatchFile(BOARD_FILE, inst.onFile);
  for (const c of inst.clients) c.end();
  inst.server.close();
}

const CHECKLIST = {
  type: "array",
  maxItems: 50,
  items: {
    type: "object",
    properties: { text: { type: "string", maxLength: 500 }, done: { type: "boolean" } },
    required: ["text"],
    additionalProperties: false,
  },
};

const SPEC_PROPS = {
  spec: {
    type: "string",
    maxLength: 10000,
    description: "Short plain-text spec: goal, behavior, out of scope, acceptance criteria.",
  },
  plan: { ...CHECKLIST, description: "Build steps; tick done as work completes." },
  branch: { type: "string", maxLength: 200 },
};

const canvas = createCanvas({
  id: "appkeys-feature-board",
  displayName: "AppKeys feature board",
  description: "Kanban board for planning AppKeys features, stored in docs/feature-board.json.",
  async open({ instanceId }) {
    wrap(() => store.load(BOARD_FILE));
    let inst = instances.get(instanceId);
    if (!inst) {
      inst = { clients: new Set() };
      inst.onFile = () => broadcast(inst);
      await startServer(inst).catch((e) => {
        throw new CanvasError("server-error", e.message);
      });
      fs.watchFile(BOARD_FILE, { interval: 1000 }, inst.onFile);
      instances.set(instanceId, inst);
    }
    return { url: inst.url, title: "AppKeys feature board" };
  },
  onClose({ instanceId }) {
    const inst = instances.get(instanceId);
    if (inst) {
      stop(inst);
      instances.delete(instanceId);
    }
  },
  actions: [
    {
      name: "list_features",
      description: "Return all features on the board.",
      handler: () => wrap(() => store.load(BOARD_FILE).features),
    },
    {
      name: "add_feature",
      description: "Add a feature to the backlog, optionally with spec fields.",
      inputSchema: {
        type: "object",
        properties: { title: { type: "string", maxLength: 200 }, ...SPEC_PROPS },
        required: ["title"],
        additionalProperties: false,
      },
      handler: ({ input }) => wrap(() => store.addFeature(BOARD_FILE, input ?? {})),
    },
    {
      name: "update_feature",
      description:
        "Edit a feature's title, spec, plan, or branch by id. The plan list is replaced whole. " +
        "The agent sets status to in-progress when it starts work the user asked for (from backlog), and to review when done (from in-progress); all other moves belong to the user.",
      inputSchema: {
        type: "object",
        properties: {
          id: { type: "string" },
          title: { type: "string", maxLength: 200 },
          status: { type: "string", enum: ["in-progress", "review"] },
          ...SPEC_PROPS,
        },
        required: ["id"],
        additionalProperties: false,
      },
      handler: ({ input }) => {
        const { id, ...patch } = input ?? {};
        return wrap(() => store.updateFeature(BOARD_FILE, id, patch, "agent"));
      },
    },
    {
      name: "remove_feature",
      description: "Delete a backlog feature by id.",
      inputSchema: {
        type: "object",
        properties: { id: { type: "string" } },
        required: ["id"],
        additionalProperties: false,
      },
      handler: ({ input }) => {
        wrap(() => store.removeFeature(BOARD_FILE, input?.id, "agent"));
        return { ok: true };
      },
    },
  ],
});

session = await joinSession({ canvases: [canvas] });
