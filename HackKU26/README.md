# HackKU26

Godot **4.6** game with **C#** (`.NET 8`).

## For people who only want to **play**

They should **not** open the project in Godot. Ship a **built executable** instead:

1. In Godot: **Project → Export…**
2. Add a preset (e.g. **Windows Desktop**), set an export path, **Export Project**.
3. Zip the exported folder and share it.

Players need **no** Godot install and **no** .NET SDK—only the files you exported for their OS.

## For people who want to **edit / run from source**

All of the following are required:

| Requirement | Notes |
|-------------|--------|
| **Godot 4.6 (.NET build)** | Use the **.NET** / **C#** download from [godotengine.org](https://godotengine.org/download/linux/), not the “standard” build without C#. |
| **.NET 8 SDK** | [Install .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0). Check: `dotnet --version` (8.x). |

Steps:

1. Clone or unzip the repo.
2. Open Godot → **Import** → choose the folder that contains **`project.godot`**.
3. Wait until the editor finishes **importing** (first open can take several minutes; `.godot/` is regenerated).
4. **Project → Tools → C# → Create C# solution** if prompted; then **Build** (or run the game; Godot may build first).

If build fails, run from the project folder:

```bash
dotnet restore
dotnet build
```

and share the error output.

## Optional: save API (`backend/`)

The FastAPI server is optional for local play. For cloud saves, run the server and set client environment variables (`HACKKU_SAVE_API`, optional `HACKKU_SAVE_API_KEY`). **Deploy steps (DigitalOcean, Cloudflare Tunnel, daily commands)** live in **[`backend/README.md`](backend/README.md)**.

---

## Troubleshooting (“works on my machine”)

Have them capture **exactly** what fails (screenshot or copy/paste):

| Symptom | Likely cause |
|--------|----------------|
| **“Failed to build project solution”** / MSBuild errors | **.NET 8 SDK** not installed, or wrong Godot (**need .NET build**). Run `dotnet --version` in a terminal (expect **8.x**). |
| **Project opens but Run does nothing / scripts missing** | Opened the **wrong folder** (must contain `project.godot`). Or import not finished—wait until the bottom status bar is idle. |
| **“C# tools” / debugger messages** | Use Godot **Mono/.NET** 4.6.x, not the small non-C# build. |
| **Game runs but save/load errors** | If they set `HACKKU_SAVE_API` to your URL but have no server/API key, saves can fail. For local-only play, **unset** `HACKKU_SAVE_API` (system env vars). |
| **macOS/Linux** | Same rules: Godot **.NET** build for that OS + **.NET 8 SDK**. |

**Send this from the project root** (after installing .NET SDK):

```bash
dotnet --info
dotnet restore
dotnet build
```

Paste the full output if anything is red. In Godot: **Editor → Toggle System Console** (Windows) or check the **Output** / **MSBuild** panel when you press Play.
