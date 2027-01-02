# Muse <-> Antigravity bridge

Honest version: Muse cannot be a model inside Antigravity — there is no API for that.
This bridge is the closest working thing:

- **Muse writes tasks** as markdown files in `tasks/` (I send them here, or push them to your GitHub repo as a PR once Tessera is on GitHub).
- **Antigravity reads them** through this MCP server (`bridge_list_tasks`, `bridge_read_task`) — no copy-pasting audits back and forth.
- **Antigravity writes reports** with `bridge_write_report` into `reports/`.
- **You push / share the report**, Muse reviews it against the task, writes the next task. Loop.

Git is the transport. If Tessera is on GitHub: you `git pull` my task PRs, Antigravity works, you push the report + code, I review. If not, drop task files in manually — still no paste-wall.

## Setup (Windows, ~3 minutes)

1. Unzip this folder into your Tessera repo root as `muse-bridge\`
   (so you have `Tessera\muse-bridge\server.mjs`, `tasks\`, `reports\`).
2. Open `%USERPROFILE%\.gemini\config\mcp_config.json`
   (Antigravity: Settings → Customizations → Installed → MCP Servers → Copy Config File Path).
   Merge this into `mcpServers` — fix the path to your repo:

```json
"muse-bridge": {
  "command": "node",
  "args": ["C:\\path\\to\\Tessera\\muse-bridge\\server.mjs"]
}
```

3. Restart Antigravity / refresh MCP servers. You should see `muse-bridge` with 3 tools.
   Node v22 is already on your PC, and the server has zero dependencies — nothing to install.

## First run

Paste this into Antigravity:

```
Use the muse-bridge tools. Call bridge_list_tasks, read the newest task,
make a plan, and wait for my approval before changing code.
When done, write your report with bridge_write_report exactly as the task says.
```

Task 001 (Tessera P0: fullscreen step-aside, no-activate, display/power messages, z-order) is already queued in `tasks/`.

## Verified / not verified

- Verified by Muse before sending: server starts, answers MCP `initialize`, `tools/list`, and all three tool calls (list, read, write) locally.
- Not verified: inside your Antigravity install — that part needs your 3-minute setup. If the server doesn't show up, send me the MCP error and I'll fix the config with you.
