---
name: pdm-checkin
description: Check SOLIDWORKS files into (or out of) the APEX PDM vault from the admin command line, cheaply and the same way every time - Download latest, check out, check in with a note, verify. Use for any vault check-out or check-in by a session (sw-laptop, sw, admin), new files or changed ones, and to list who has what or test PartNos before a check-in.
---

# PDM check-in / check-out (admin command line)

Script: `pdm-vault.ps1` beside this file. One line per file. Run with
`powershell -NoProfile -ExecutionPolicy Bypass -File <path>\pdm-vault.ps1 <command> ...`.
It needs the PDM app (pdm.exe) and the AWS `pdm-admin` SSO login (if AWS says the token expired, ask Grant to run `aws sso login --profile pdm-admin`).

## Rules (firm)
- **Grant's word first** for every check-out and check-in (A258, A327). Tell him at the laptop before checking out under the admin login: those files show in HIS PDM page's Check in tab as his.
- **One pdm command at a time**, never two at once.
- **Download latest before every check-out** (A258).
- **No command-line `get` while Grant has files checked out from his PDM page on this PC** (read-only bug, fixed in code, not yet released). Check `locks` first.
- Never `pdm undo` changed work, never edit files someone else holds, never rename in Explorer (SOLIDWORKS Save As / Rename only).
- ACC / cloud: never upload (A313). The PDM vault is fine in an approved job (A317).

## Steps
1. `locks`: who has what. Stop if someone else holds a file you need.
2. `get`: Download latest.
3. Changed files: `checkout <files>`. Each must show "CHECKED OUT by pdm-admin" and WRITABLE.
   New files: no check-out. Make them directly at their final P:\ path (folder = place), with PartNo + Description per configuration.
4. Make the change in SOLIDWORKS: Ctrl+Q, save, close all documents.
5. New PartNos: `partnos <PartNo...>`. All must be "free".
6. `checkin <files> -Note "<decision>: <what>"`, with **parts first, then sub-assemblies, then the top**; profiles (.sldlfp) before the parts that use them. The script verifies afterwards: every line must read "in vault … unlocked … missing refs 0 … read-only". Any "NOT IN VAULT", "PartNo already used" or missing refs > 0: stop and report.
7. Optional: DmRefPaths on the tops (0 references outside P:\).
8. Report to the asker: the script's lines, unchanged.

## Notes
- The PDM page can't add new .sldlfp files; use this command line.
- A check-in with no change just releases the file ("No changes … released").
- Profiles and REF- parts carry no PartNo; that's fine.
