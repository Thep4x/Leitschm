# Leitschm

[简体中文](../README.md) · **English**

A lightweight prompt manager for Windows. Search by keyword, filter by tag, and combine prompts in the order you select them. You can set the panel to open when you hover over the floating icon and hide when you click outside.

[Download for Windows](https://github.com/Thep4x/Leitschm/releases/latest/download/Leitschm.exe) · [Build from source](#build-from-source)

Requires Windows 10 or 11 and .NET Framework 4.8. Save `Leitschm.exe` in a folder you can write to, then double-click it to run.

### Insert a prompt

Click where you want the text to go. In Leitschm, select one or more prompts and click the paper plane.

![Filtering prompts by tag and inserting one into Notepad](insert.gif)

### Send automatically

Turn on **Options → Auto-Enter after insert** to press Enter after inserting text. This is off by default. Enabling it may also send any draft already in the text box.

![Enabling Auto-Enter and sending a prompt in a chat window](send.gif)

### Data and privacy

Leitschm stores prompts and backups in plain text alongside the app. **Export Prompts Only** excludes settings and recent activity but includes every prompt. Review the file before sharing.

Some apps require Leitschm to paste through the clipboard. It tries to restore the previous contents afterward.

### Build from source

Open Windows PowerShell in the `src` folder and run the following command.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

Add `-Check` for automated tests or `-CheckSend` for an interactive test that switches windows and temporarily changes the clipboard.

[Personal, non-commercial use only](../LICENSE)
