# SOLIDWORKS gate: one queue for the single seat (APEX-A181, A180 c)

Admin brief, 29 Nov 2026. Dev builds the SwCmd side and App builds the Desk side. It builds on what is already there (`docs\briefs\desk-v2.md` section 2: `lock.json`, `pause.json`, exit codes 4 and 5, safe points). **Not used by tonight's run until it's tested.**

## What Grant gets

- One queue for SOLIDWORKS. The Desk shows who has it, what for, since when and until about when, and who's waiting.
- **Pause**: he ducks in for a quick check. The holder stops at its next safe point, and Grant has SOLIDWORKS. **Resume**: the holder carries on from where it stopped. (This exists today.)
- **Let through**: a short urgent job goes ahead of a long one. The long one yields at its next safe point and carries on afterwards.

## Files (in `C:\code\pdm\desk\sw\`, as today)

| File | Change |
| --- | --- |
| `lock.json` | Adds `until` (UTC, the holder's estimate) and `step` (a short text of where the round is). Both are optional, so old callers still work. |
| `pause.json` | Adds an optional `for` (`"grant"`, the default, or a role) and `reason`. A pause for a role is how "let through" works. |
| `queue.json` (new) | `[{id, role, purpose, estMinutes, urgent, requestedAt}]`, in order. Written only through SwCmd (atomic: temp file then rename). The Desk's Let through goes through a Desk API that rewrites it the same way. |

## SwCmd (Dev)

- `queue add --as <role> --purpose <text> --minutes <n> [--urgent]` adds an entry and prints its id and place. An urgent entry goes to the front. `queue list` prints the queue. `queue remove --as <role> <id>` removes one.
- `lock --as <role> [--purpose] [--minutes <n>]`: when the lock is free, only the head of the queue (or anyone, if the queue is empty) gets it, otherwise 5. Taking the lock removes the caller's queue entry. `--minutes` sets `until`.
- `step --as <role> <text>` updates `step` in the holder's lock (no SOLIDWORKS needed).
- **Urgent entry while a round is held:** SwCmd writes `pause.json {for: <urgent role>, reason}`. The holder yields at its next safe point exactly as for Grant today (exit 4, close-all, unlock), and SwCmd puts the yielded round back at the front of the queue, behind the urgent one. When the urgent role unlocks, `pause.json` is cleared and the yielded round gets the lock again.
- With `pause.json {for: X}`, only X (or `grant`) may lock, as `--as grant` works today.

## Safe points (sessions)

Unchanged from desk-v2: between files or steps, with nothing unsaved and never half-way through a change. In addition: **never inside a pdm check-in or check-out call**. Files may stay checked out across a pause. On resume, a session re-reads its own notes and carries on from the last finished step.

## Desk (App)

- The SOLIDWORKS strip shows the holder, purpose, step, since and until ("about 01:30Z"), and below it the queue (role, purpose, about how long, urgent).
- Pause and Hand back as today. **Let through** on a queue entry marks it urgent and moves it to the front (through a Desk API that rewrites `queue.json` atomically).
- A lock past its `until` by more than 30 min shows amber, "running over".

## Test before use (Dev and App, no real SOLIDWORKS work)

Two dummy roles take turns with a short `status` command. Check: queue order, the urgent yield and resume, Grant's Pause and Resume, a stale lock, and two `queue add` calls at once. Then one real round, by agreement with Grant.
