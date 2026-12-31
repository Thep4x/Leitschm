# Leitschm

A portable prompt manager for Windows 10 and 11. Requires .NET Framework 4.8.

[Download Leitschm.exe](https://github.com/Thep4x/Leitschm/releases/latest/download/Leitschm.exe) · [中文](../README.md)

Save the executable in a writable folder and run it. You can enable hover to expand the floating icon and click outside to collapse the panel. Click the target text field, then search or filter by tag in Leitschm. Select one or more prompts and click the paper plane to insert them in order.

![Filter and insert a prompt into Notepad](insert.gif)

To send immediately, enable automatic Enter in Options. This can also submit an existing draft. It is off by default.

![Insert and send in a chat window](send.gif)

**Data and privacy**

The app stores prompts and backups in plain text beside the executable. Use **Export Prompts Only** to exclude preferences and recent activity. Review all prompts before sharing. Some apps require temporary clipboard access. Leitschm attempts to restore the previous clipboard contents after pasting.

**Build**

From `src`, run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`. Add `-Check` for automated tests or `-CheckSend` for an interactive clipboard and typing test.

[Personal, non-commercial use only](../LICENSE)
