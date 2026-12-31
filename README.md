# Leitschm

Windows 提示词管理工具。按 `Ctrl+Alt+Q` 唤出，搜索或按标签筛选，再把选中的提示词写入当前输入框。支持多选拼接和中英文界面。

[下载 Windows 版](https://github.com/Thep4x/Leitschm/releases/latest/download/Leitschm.exe) · [使用与构建指南](src/README.md) · [English](docs/README.en.md)

适用于 Windows 10 / 11，需要 .NET Framework 4.8。将 `Leitschm.exe` 放在可写目录，双击运行。

### 写入输入框

先把光标放到目标位置，再唤出 Leitschm，选好提示词后点击纸飞机。

![按标签筛选提示词并写入记事本](docs/insert.gif)

### 写入后自动发送

在「选项」中开启「写入后自动按回车」。默认关闭，开启后输入框里的草稿也可能一起发出。

![开启自动回车并在聊天窗口发送提示词](docs/send.gif)

词库和备份以明文保存在程序目录。[数据与隐私](PRIVACY.md) · [仅限个人非商业使用](LICENSE)
