# Trial: SOLIDWORKS work on the laptop

**What this is:** the SOLIDWORKS jobs (vault changes and exports) move from this PC to your laptop, so this PC stops slowing down. The SOLIDWORKS helper session ("sw") runs on the laptop, and you and the other sessions talk to it from here. SOLIDWORKS stays installed on this PC as a fallback.

**What you need:** the laptop, its charger and network, about 1.5 to 2 hours (mostly downloads), and your logins for SOLIDWORKS, GitHub, AWS and Claude.

Do the steps in order. One step at a time; each says how to check it worked. Where a step says PowerShell: Start menu, type `PowerShell`, press Enter.

---

## Part 1: SOLIDWORKS licence

A normal (standalone) SOLIDWORKS licence runs on **one computer at a time**. Unless you have a second seat, you move it: switch it off here, then switch it on there. Both take a couple of minutes online, and you can move it back the same way.

| # | Step | Check |
|---|---|---|
| 1.1 | On the laptop, open SOLIDWORKS and check its version: **Help > About SOLIDWORKS**. It needs to be **2026** (SP3), the same as this PC; files saved in 2026 won't open in older versions. If it's older, install 2026 first (same installer as this PC). | About box says 2026 |
| 1.2 | On **this PC**: close everything in SOLIDWORKS, then **Help > Licenses > Deactivate** (older wording: **Help > Deactivate Licenses**). Tick SOLIDWORKS, choose **Automatically over the internet**, Next, Finish. | The wizard says it deactivated |
| 1.3 | On the **laptop**: open SOLIDWORKS. It asks to activate; choose **Automatically over the internet**, Next, Finish. | SOLIDWORKS opens with no licence warning |

If you have a second seat, or your reseller account shows two activations, skip 1.2. Either way, check with your reseller if 1.3 says "activation count exceeded".

---

## Part 2: The vault on the laptop

You probably have parts of this already from the October move. Check each one, and only do what's missing.

| # | Step | Check |
|---|---|---|
| 2.1 | The vault app: Start menu **PDM**. If it isn't there, run `PDM-win-Setup.exe` (from Dropbox, as for James). | The PDM page opens and shows a version number |
| 2.2 | The Document Manager key. In PowerShell: `[bool]$env:SW_DM_KEY`. If it prints False, set it as in `docs\setup-machine.md` step A3 (I'll give you the key privately). | Prints True |
| 2.3 | The vault folder and drive P:. In PowerShell: `subst`. It should show `P:\: => C:\PDM` (or wherever the laptop's copy lives). If it's missing, follow `docs\setup-machine.md` step A5, then restart Windows. | P:\ opens in File Explorer |
| 2.4 | SOLIDWORKS file settings: **Tools > Options > System Options > File Locations**, choose **Referenced Documents**, and make the list empty. | The list is empty |
| 2.5 | Log in on the PDM page, then press **Get latest**. The first full download takes a while (about 960 files). | Files appear under P:\, all read-only |
| 2.6 | The AWS admin login. In PowerShell: `aws sts get-caller-identity --profile pdm-admin`. If it fails, check the profile lines in `%USERPROFILE%\.aws\config` against the box in `docs\setup-machine.md` (B6), then run `aws sso login --profile pdm-admin` and approve it in the browser. | Shows account 588966315587 |

---

## Part 3: The tools

| # | Step | Check |
|---|---|---|
| 3.1 | The PDM code. In PowerShell: `cd C:\code\pdm` then `git pull`. If the folder isn't there: `git clone https://github.com/gelliott1972/pdm.git C:\code\pdm`. | `git log -1` shows today's date |
| 3.2 | The APEX code (the export check kit lives there): `git clone https://github.com/gelliott1972/apex.git C:\code\apex`, or `git pull` if it's there. | `C:\code\apex\stepkit` exists |
| 3.3 | Python 3.12, if `py -3.12 --version` fails: `winget install Python.Python.3.12`. | Prints 3.12.x |
| 3.4 | Python parts for the checks: `py -3.12 -m pip install --user cadquery-ocp numpy openpyxl pymupdf` (several hundred MB). | `py -3.12 -c "import OCP, numpy"` prints nothing (no error) |
| 3.5 | The SOLIDWORKS helper programs (they're built on each PC, not stored in git). In PowerShell: `powershell -File C:\code\pdm\tools\build.ps1`. SW will give you one more line for its own helpers when it starts (step 4.3). | No errors at the end |
| 3.6 | Work folders: make `C:\PDM-work`. The export output folder is in Part 5. | Folder exists |
| 3.7 | The two helper skills (one checks the PC's load, one makes sure questions to you are in plain words). In File Explorer, copy the folders `pc-load` and `ask-grant` from `Dropbox\Unilumin Shared\APEX-Claude-Transfer\laptop setup\skills\` into `C:\Users\<your laptop user name>\.claude\skills\` (make the `skills` folder if it isn't there). | Both folders are there, each with a `SKILL.md` inside |
| 3.8 | The load-check script: it comes with the APEX code from step 3.2. If `C:\code\apex\tools\pc-load.ps1` isn't there, copy it from the same Dropbox folder. | The file exists |

---

## Part 4: The SOLIDWORKS helper (sw) on the laptop

Only one sw may run at a time. **Close sw on this PC first**: tell me or apex-admin, and we'll close it at a safe point.

| # | Step | Check |
|---|---|---|
| 4.1 | Claude Code. In PowerShell: `claude --version`. If it's missing: `irm https://claude.ai/install.ps1 \| iex`, then `claude`, and sign in. | Shows a version |
| 4.2 | Start sw: open **Windows Terminal**, then `cd C:\code\pdm\sw` and `claude --dangerously-skip-permissions --remote-control sw -n sw`. Accept the folder prompt. | The window shows Remote Control connected |
| 4.3 | First message to it: "Read your CLAUDE.md and status.md. You're now on the laptop. Check SOLIDWORKS 2026 opens from your tools, build your helpers, and tell Admin you're ready." | sw replies and Admin hears from it |
| 4.4 | I check from this PC that I can message sw and that its replies reach me. If replies don't come back (Remote Control between machines can be limited), the fallback is that sw writes its reports to a shared Dropbox folder and I read them from there. | I confirm the message route works, or that the fallback is set up |

---

## Part 5: Getting results back to this PC, and vault safety

**Exports:** on the laptop, sw writes each export to a Dropbox folder, e.g. `Dropbox\Unilumin Shared\APEX-Claude-Transfer\sw-runs\`. Dropbox copies it to this PC, and wireframe and the other checks read it from there. One setting change in the export tools, which SW and Dev make.

**Two PCs, one vault: the rules**

| Rule | Why |
|---|---|
| Every check-out is preceded by **Get latest** on that PC (your rule from today) | So nobody edits an old copy |
| Each file is checked out on **one PC only**. The vault records which PC holds it (it'll show "Grant on <laptop name>") | So the two PCs never edit the same file |
| On this PC, no session checks anything out while sw on the laptop is working | The laptop is now where model changes happen |
| James carries on as today; both PCs see his locks | Same as now |

---

## Part 6: The test

| # | Step | Check |
|---|---|---|
| 6.0 | Before the export, sw on the laptop runs the load check (the pc-load skill) and tells you, in plain words, how busy the laptop is: memory and processor. | You get a short "before" reading |
| 6.1 | sw makes one plain export of A-06 from the current vault, with nothing else running. It re-runs the load check about every 10 minutes during the export, and once after. The laptop has less memory than this PC, so sw watches memory against the skill's yardsticks: above 75% is busy, above **85%** sw tells you **before carrying on**. | It finishes with RESULT OK, and you get the readings with times |
| 6.2 | It's compared with the A-06 export made on this PC on 29 Nov (the 21:18 run). | The check kit shows no geometry differences, and the LED report file is the same |
| 6.3 | The time is compared: this PC took about 32 minutes. | We know whether the laptop is quick enough |
| 6.4 | This PC's memory and speed while it runs (it should barely notice). | You can work normally here |
| 6.5 | sw sends one plain summary: export time, result, and the laptop's highest memory and processor use during the run. | You can decide whether the laptop is up to it |

If the laptop is too slow or the test fails: move the licence back (step 1.2 on the laptop, 1.3 on this PC), and sw goes back to this PC.

---

## Things I don't know yet

- Whether your licence is a single seat (then it has to move) or has a second activation.
- Whether the laptop already has SOLIDWORKS **2026**.
- Whether Remote Control lets sw's replies reach me across the two machines (step 4.4 tests it; Dropbox is the fallback).
