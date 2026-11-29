# SOLIDWORKS gate: one queue for the single seat (APEX-A181, A180 c)

Admin brief, 29 Nov 2026. Dev builds the SwCmd side and App builds the Desk side. It builds on what is already there (`docs\briefs\desk-v2.md` section 2: `lock.json`, `pause.json`, exit codes 4 and 5, safe points). **Not used by tonight's run until it's tested.**

## What Grant gets

- One queue for SOLIDWORKS. The Desk shows who has it, what for, since when and until about when, and who's waiting.
- **Pause**: he ducks in for a quick check. The holder stops at its next safe point, and Grant has SOLIDWORKS. **Resume**: the holder carries on from where it stopped. (This exists today.)
- **Let through**: a short urgent job goes ahead of a long one. The long one yields at its next safe point and carries on afterwards.

## Files (in `C:\code\pdm\desk\sw\`, as today). Format agreed with App, 29 Nov

| File | Written by | Fields |
| --- | --- | --- |
| `lock.json` | SwCmd, as now | `{holder, purpose, since, kind, pid}` plus optional `until` (UTC ISO, the holder's estimate), `queueId` (the queue item it's running) and `step` (a short text of where the round is). Old callers still work. |
| `queue.json` (new) | SwCmd only (atomic: temp file then rename) | `{updatedAt, items: [{id, session, purpose, minutes, urgent, requestedAt}]}`, in the order they'll run. The Desk only reads it. |
| `pause.json` | the Desk (Grant), or SwCmd for an urgent let-through | `{requestedAt, by}`, plus optional `for` (a session; absent = Grant) and `reason`. |
| `letthrough.json` (new) | the Desk only | `{id, by, at}`: Grant asks for queue item `id` to go next. SwCmd moves it to the front, marks it urgent and deletes the file. |

## SwCmd (Dev)

- `queue add --as <session> --purpose <text> --minutes <n> [--urgent]` adds an item and prints its id and place. An urgent item goes to the front. `queue list` prints the queue. `queue remove --as <session> <id>` removes one.
- **Every SwCmd call** (including `status` and `queue list`) first applies a waiting `letthrough.json`.
- `lock --as <session> [--purpose] [--minutes <n>]`: when the lock is free, only the head of the queue (or anyone, if the queue is empty) gets it, otherwise 5. Taking the lock removes the caller's queue item and sets `queueId`. `--minutes` sets `until`.
- `step --as <session> <text>` updates `step` in the holder's lock (no SOLIDWORKS needed).
- **An urgent item at the front while a round is held:** SwCmd writes `pause.json {for: <urgent session>, reason}`. The holder yields at its next safe point exactly as for Grant today (exit 4, close-all, unlock), and SwCmd puts the yielded round back in the queue right behind the urgent one. When the urgent session unlocks, SwCmd clears that `pause.json`, and the yielded round can lock again.
- With `pause.json {for: X}`, only X (or `grant`) may lock, as `--as grant` works today.

## Safe points (sessions)

Unchanged from desk-v2: between files or steps, with nothing unsaved and never half-way through a change. In addition: **never inside a pdm check-in or check-out call**. Files may stay checked out across a pause. On resume, a session re-reads its own notes and carries on from the last finished step.

## Desk (App)

- The SOLIDWORKS strip as now, plus "until HH:MM" and the `step`. Below it, the queue: position, session, purpose, about N min, and an urgent tag.
- Pause and Resume (Resume = delete `pause.json` and run `SwCmd unlock --as grant`, as Hand back does now).
- **Let through next** on each item writes `letthrough.json`. The Desk shows "asked to go next" until the file is gone.
- A lock past its `until` by more than 30 min shows amber, "running over". A `letthrough.json` still there after 10 min shows "not picked up yet". `queue.json` only changes when the queue changes, so an old `updatedAt` on its own isn't a problem.
- Anything missing is simply not shown.

## Memory recycle (added 29 Nov, after the 77 GB leak; Grant OK via apex-admin)

- `SwCmd status` also prints SOLIDWORKS's PID and private memory.
- `SwCmd recycle --as <holder> [--limit-gb 20] [--force]`: only the lock holder may run it, and only with no documents open (otherwise exit 2). If private memory is over the limit (or `--force` is given), it exits SOLIDWORKS cleanly (ending it after 30 s if needed) and starts a fresh `SldWorks.Application.34`. It writes `lock.json` `lastRecycle {at, fromGB, oldPid, newPid}` and a line in `desk\swecycle.log`.
- Sessions call it at a safe point between long jobs. The Desk shows "SOLIDWORKS restarted HH:MM (was N GB)".

## Test before use (Dev and App, no real SOLIDWORKS work)

Two dummy roles take turns with a short `status` command. Check: queue order, the urgent yield and resume, Grant's Pause and Resume, a stale lock, and two `queue add` calls at once. Then one real round, by agreement with Grant.
