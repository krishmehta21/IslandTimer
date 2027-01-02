#!/usr/bin/env node
// Muse <-> Antigravity bridge: zero-dependency MCP stdio server.
// Exposes task files (written by Muse, synced via Git) to Antigravity,
// and lets Antigravity write reports back for Muse to review.
import { readFileSync, writeFileSync, readdirSync, existsSync, mkdirSync } from "node:fs";
import { dirname, join, basename } from "node:path";
import { fileURLToPath } from "node:url";
import readline from "node:readline";

const root = dirname(fileURLToPath(import.meta.url));
const tasksDir = join(root, "tasks");
const reportsDir = join(root, "reports");
mkdirSync(tasksDir, { recursive: true });
mkdirSync(reportsDir, { recursive: true });

const tools = [
  {
    name: "bridge_list_tasks",
    description: "List task files Muse has queued for Antigravity, newest first.",
    inputSchema: { type: "object", properties: {} },
  },
  {
    name: "bridge_read_task",
    description: "Read one queued task by file name (from bridge_list_tasks).",
    inputSchema: {
      type: "object",
      properties: { name: { type: "string", description: "Task file name, e.g. 001-tessera-p0.md" } },
      required: ["name"],
    },
  },
  {
    name: "bridge_write_report",
    description: "Write a completion/audit report back for Muse to review. Include what changed, files touched, build/test results, and before/after measurements.",
    inputSchema: {
      type: "object",
      properties: {
        name: { type: "string", description: "Report file name, e.g. 001-tessera-p0-report.md" },
        content: { type: "string", description: "Full markdown report" },
      },
      required: ["name", "content"],
    },
  },
];

function safeName(name) {
  const base = basename(String(name || ""));
  if (!base || !base.endsWith(".md")) throw new Error("name must be a .md file name");
  return base;
}

function callTool(name, args = {}) {
  if (name === "bridge_list_tasks") {
    const files = readdirSync(tasksDir).filter((f) => f.endsWith(".md")).sort().reverse();
    return files.length ? files.join("\n") : "(no tasks queued)";
  }
  if (name === "bridge_read_task") {
    const path = join(tasksDir, safeName(args.name));
    if (!existsSync(path)) throw new Error(`task not found: ${args.name}`);
    return readFileSync(path, "utf8");
  }
  if (name === "bridge_write_report") {
    const path = join(reportsDir, safeName(args.name));
    writeFileSync(path, String(args.content || ""), "utf8");
    return `report written: reports/${basename(path)}`;
  }
  throw new Error(`unknown tool: ${name}`);
}

function send(obj) {
  process.stdout.write(JSON.stringify(obj) + "\n");
}

const rl = readline.createInterface({ input: process.stdin });
rl.on("line", (line) => {
  if (!line.trim()) return;
  let msg;
  try { msg = JSON.parse(line); } catch { return; }
  const { id, method, params } = msg;
  if (id === undefined || id === null) return; // notification
  try {
    if (method === "initialize") {
      send({ jsonrpc: "2.0", id, result: {
        protocolVersion: params?.protocolVersion || "2024-11-05",
        capabilities: { tools: {} },
        serverInfo: { name: "muse-bridge", version: "1.0.0" },
      }});
    } else if (method === "ping") {
      send({ jsonrpc: "2.0", id, result: {} });
    } else if (method === "tools/list") {
      send({ jsonrpc: "2.0", id, result: { tools } });
    } else if (method === "tools/call") {
      const text = callTool(params?.name, params?.arguments);
      send({ jsonrpc: "2.0", id, result: { content: [{ type: "text", text }] } });
    } else {
      send({ jsonrpc: "2.0", id, error: { code: -32601, message: `method not found: ${method}` } });
    }
  } catch (err) {
    send({ jsonrpc: "2.0", id, result: { content: [{ type: "text", text: `error: ${err.message}` }], isError: true } });
  }
});
