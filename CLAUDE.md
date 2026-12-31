# TFWR Leaderboard Automation

This project automates leaderboard script development for **The Farmer Was Replaced** (TFWR). A BepInEx mod exposes a REST API on `localhost:8787` that lets you submit scripts, run in-game simulations, and capture results programmatically.

## Project Structure

```
mod/                    BepInEx plugin source + API docs (see mod/README.md)
documentation/
  builtins.py           Game API stubs (all available functions, types, enums)
  docs/                 Game mechanics, scripting reference, unlock guides
  docs/unlocks/
    leaderboard.md      Leaderboard win conditions and starting inventories
    simulation.md       simulate() function reference
iterations/             Iteration scripts, results, notes, and tracker
  iteration_tracker.json  Master tracker for all iterations
diagnostics/            Diagnostic scripts and calibration data
```

## Game Interpreter Restrictions

TFWR uses a custom Python-like interpreter, NOT standard CPython. The following patterns are **unsupported** and will cause parse or runtime errors:

- **No triple-quoted strings** (`"""..."""` or `'''...'''`) -- use `# comments` instead
- **No ternary expressions** (`a if cond else b`) -- use explicit `if`/`else` blocks
- **No list multiplication** (`[0] * N`) -- use `append` in a loop
- **No `.reverse()` method** -- build a reversed copy with an index loop
- **No `sum()` builtin** -- use an explicit accumulator loop
- **No `print()`** for captured output -- use `quick_print()` exclusively

### Safe patterns

```python
# Comments (not docstrings)
# This function does X

# Conditional assignment
result = 0
if condition:
    result = a
else:
    result = b

# List initialization
lst = []
for i in range(N):
    lst.append(0)

# Reversing a list
reversed_lst = []
for i in range(len(lst) - 1, -1, -1):
    reversed_lst.append(lst[i])

# Summing a list (sum() is not available)
total = 0
for val in lst:
    total = total + val
```

## REST API Quick Reference

The game must be running with the TFWRRemoteAPI mod loaded. Full docs: `mod/README.md`.

| Endpoint | Method | Purpose |
|---|---|---|
| `/status` | GET | Game readiness, active save, mod/game versions, `compat_warnings` |
| `/run-script` | POST | Submit and execute a script (parse errors come back as HTTP 400 with `line`) |
| `/poll` | GET | Run `state`, runtime `error`, leaderboard result, `run_times`, full output, inventory |
| `/output` | GET | Output only (`?since=<next_offset>` for incremental reads) |
| `/inventory` | GET | Get current farm inventory |
| `/stop` | POST | Stop any active execution and return the game to an idle farm |
| `/dismiss` | GET/POST | Dismiss leaderboard result screen (auto-dismissed after 3s for API-started runs) |
| `/delete-script` | POST | Delete a script file and close its code window |
| `/saves` | GET | List saves and the active one |
| `/load-save` | POST | Load a save and close the title menu |
| `/overlay` | POST | On-screen caption strip and scoreboard panel for people watching |
| `/camera` | GET/POST | Frame the farm (`{"fit": true}`), set zoom, or release the view |
| `/window` | POST | Open, move or close code windows without running anything |
| `/type` | POST | Type text into a code window at a human pace |
| `/studio` | POST | Teaching aids for recordings: plant labels, drone trails, hide the clock, change sim speed |
| `/leaderboard` | GET | Read-only Steam leaderboard: entry count, top times, percentiles, rank of a time; use `python3 scripts/leaderboard.py <Leaderboard> [time]` |
| `/screenshot` | GET | Save the current frame; use `python3 scripts/screenshot.py out.png` |

Errors use HTTP status codes (400/404/405/409/503/504) with a JSON `{"error": ...}` body; `scripts/api.py` returns these as dicts with `error` and `http_status` rather than raising.

**After a game update:** rebuild the mod (`cd mod && bash build.sh`), restart the game, and check that `compat_warnings` in `/status` is empty. `documentation/` is a local (gitignored) copy of the game's `StreamingAssets/Languages/EN` docs plus `builtins.py`; re-copy it from the game install when the game updates.

**Save check:** the game can start on a blank `Save0` (it misreads a save name like `1.0`). If scripts fail with "Unlocks.X must be unlocked", check `active_save` in `/status` and run `python3 scripts/load_save.py <name>`.

### Submitting scripts

Use `mode: "execute"` by default. To run leaderboard-style simulations, call `leaderboard_run()` or `simulate()` from within the script itself (this is what `scripts/run_algorithm.py` does). The mod also has `mode: "simulate"` and `mode: "leaderboard"`, which run a file directly without a runner script; see `mod/README.md`.

```bash
curl -s -X POST http://localhost:8787/run-script \
  -d '{"code": "<script_code>", "filename": "<name>", "mode": "execute"}'
```

### leaderboard_run() (primary -- recommended)

Uses exact fixed starting conditions for each leaderboard. Internally repeats the script for 2 hours of game time and averages results.

```
leaderboard_run(leaderboard, filename, speedup)
```

- `leaderboard`: e.g. `Leaderboards.Hay_Single`, `Leaderboards.Dinosaur`
- `filename`: name of a code file already in the game workspace
- `speedup`: speed multiplier (5000 recommended)
- Returns: `None` -- have the algorithm script self-report timing with `quick_print("FINAL_TIME: ", get_time())`. The mod independently reports each repetition's time (`run_times`) and the game's final result (`leaderboard`: completed, average, runs) in `/poll`.
- API-started runs are never submitted to the Steam leaderboard; only runs the user starts by hand in the game are.

See `documentation/docs/unlocks/leaderboard.md` for all leaderboard names and win conditions.

### simulate() (fallback -- for seed control)

Use when you need reproducible runs with specific seeds or custom starting conditions.

```
run_time = simulate(filename, sim_unlocks, sim_items, sim_globals, seed, speedup)
```

- Returns: simulation time in seconds
- See `documentation/docs/unlocks/simulation.md` for full details
- See `documentation/docs/unlocks/leaderboard.md` for equivalent simulation parameters per leaderboard

## Iteration Conventions

### File naming

| File | Pattern |
|---|---|
| Algorithm script | `iterations/iteration_<n>_<name>.py` |
| Results JSON | `iterations/iteration_<n>_results.json` |
| Analysis notes | `iterations/iteration_<n>_notes.md` |
| Diagnostic script | `diagnostics/diag_<leaderboard>_<what>.py` |
| Calibration data | `diagnostics/calibration_<leaderboard>.json` |
| Master tracker | `iterations/iteration_tracker.json` |

### Running benchmarks (`scripts/run_algorithm.py`)

The **leaderboard** skill resolves whether to use an **observer preview** (ask the user if not specified). Run:

`python3 scripts/run_algorithm.py <path> <game_filename> <Leaderboard> [speedup] [--demo-seconds N] [--save NAME]`

When `N` > 0, the helper runs `leaderboard_run` at **1×** for `N` wall-clock seconds (then stops) before the high-speed benchmark. Default omits the preview (`N` omitted = 0). For `iteration_<n>_results.json`, parse `FINAL_TIME` only from the **benchmark** phase, not the preview (see `.claude/skills/iterate/SKILL.md` Step 2).

### Results JSON schema

```json
{
  "iteration": 1,
  "name": "descriptive_name",
  "leaderboard": "Hay_Single",
  "timestamp": "2026-04-06T12:00:00Z",
  "strategy_summary": "1-2 sentence description of approach",
  "method": "leaderboard_run",
  "n_runs": 10,
  "win_rate": 1.0,
  "mean_time_seconds": 123.456,
  "std_time_seconds": 2.345,
  "best_time_seconds": 120.1,
  "worst_time_seconds": 128.9,
  "runs": [
    {"run": 0, "time_seconds": 121.5},
    {"run": 1, "time_seconds": 124.2}
  ]
}
```

### Notes markdown template

```markdown
# Iteration <n>: <name>

## Strategy
What this iteration attempts and why.

## Results
Key metrics: win rate, mean/std/best/worst times, comparison to previous iteration.

## Analysis
What worked, what didn't, bottlenecks identified.

## Next Steps
Concrete ideas for the next iteration.
```

### Tracker JSON schema

```json
{
  "leaderboard": "Hay_Single",
  "best_iteration": 3,
  "best_mean_time": 98.7,
  "recap_url": "https://claude.ai/artifact/...",
  "iterations": [
    {
      "id": 1,
      "name": "basic_sweep",
      "script": "iterations/iteration_1_basic_sweep.py",
      "results": "iterations/iteration_1_results.json",
      "notes": "iterations/iteration_1_notes.md",
      "mean_time_seconds": 123.456,
      "win_rate": 1.0,
      "timestamp": "2026-04-06T12:00:00Z"
    }
  ]
}
```

`recap_url` is optional: the published recap page for this leaderboard (`python3 scripts/session_recap.py` builds it; the **leaderboard** skill publishes it at the end of a session).

## Skills

In Cursor, the same three skills are available under `.cursor/skills/<name>/SKILL.md` (symlinked to `.claude/skills/`).

- **leaderboard** -- Full flow from a user prompt to the strongest script: read `.claude/skills/leaderboard/SKILL.md`; resolves observer demo (ask if needed); loops by following **iterate** until stop criteria (max iterations, diminishing returns, user direction).
- **iterate** -- Exactly one iteration: optional diagnostics, new script, simulate, results JSON, notes, tracker update, cleanup. Read `.claude/skills/iterate/SKILL.md` (often invoked manually as `/iterate <leaderboard>` or driven by **leaderboard**).
- **invoke** -- Reference knowledge for submitting and running scripts via the REST API (loaded automatically when relevant). Read `.claude/skills/invoke/SKILL.md`.

## Key Documentation References

- `documentation/builtins.py` -- All game functions, types, and enums (read this first for any new leaderboard)
- `documentation/docs/unlocks/leaderboard.md` -- Win conditions and starting inventories for every leaderboard
- `documentation/docs/unlocks/simulation.md` -- How `simulate()` works
- `documentation/docs/scripting/` -- Language reference (variables, loops, functions, lists, dicts, etc.)
- `documentation/docs/unlocks/` -- Mechanics for each game feature (plants, mazes, dinosaurs, etc.)
