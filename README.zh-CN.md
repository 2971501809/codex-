# Codex 历史同步工具

这个小工具用于把本机 Codex 的历史会话、归档会话、自动化、记忆和本地状态备份出来，再恢复到当前登录的 Codex 本地数据目录。它适合这种场景：

- 你要从旧 Codex 账号切换到新账号，但还想继续看到这台电脑上的历史记录。
- 你要在重装、换号、折腾配置前，先给 Codex 本地历史做一个可恢复备份。
- 你只想迁移工作上下文，不想复制旧账号登录状态。

## 最简单用法

1. 在旧账号还能看到历史时，双击 `backup-codex-history.bat`。
2. 退出旧账号，登录新账号。
3. 完全关闭 Codex。
4. 双击 `restore-codex-history-to-new-account.bat`。
5. 重新打开 Codex，历史应该会出现在新账号的本地环境里。

默认备份位置：

```text
桌面\CodexHistoryBackups
```

恢复脚本会自动使用这个目录里最新的 `codex-history-backup-*.zip`。

## 安全边界

工具默认不会备份或恢复这些文件：

- `auth.json`
- `cap_sid`
- `installation_id`
- `.sandbox-secrets`
- `.sandbox`
- `.sandbox-bin`
- `.tmp`
- `tmp`

也就是说，它不会把旧账号的登录凭据、会话令牌、安装身份或沙盒密钥带到新账号。备份包里仍然会包含你的对话内容、项目路径和本地工作上下文，请把 zip 当作隐私文件保存。

## 命令行用法

查看状态：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\CodexHistorySync.ps1 -Mode Status
```

备份：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\CodexHistorySync.ps1 -Mode Backup
```

恢复最新备份：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\CodexHistorySync.ps1 -Mode Restore
```

恢复指定备份：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\CodexHistorySync.ps1 -Mode Restore -BackupPath "C:\Users\你的用户名\Desktop\CodexHistoryBackups\codex-history-backup-20260421-170000.zip"
```

演练，不实际写入：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\CodexHistorySync.ps1 -Mode Backup -DryRun
```

包含已安装 skills 或 plugins：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\CodexHistorySync.ps1 -Mode Backup -IncludeSkills -IncludePlugins
```

连同 `config.toml` 一起备份：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\CodexHistorySync.ps1 -Mode Backup -IncludeConfig
```

`config.toml` 默认不备份，因为它可能包含你手动配置的第三方工具参数；确认里面没有敏感配置时再加 `-IncludeConfig`。

## 恢复前会自动做什么

恢复前，脚本会先给当前 Codex 本地数据做一个安全备份，文件名类似：

```text
codex-history-safety-before-restore-20260421-170000.zip
```

如果恢复后发现不对，可以用这个安全备份再恢复回去。

## 注意事项

- 恢复时最好先完全关闭 Codex，否则数据库文件可能正在被占用。
- 如果脚本检测到 Codex 正在运行，恢复会默认停止；确认要冒险时才使用 `-Force`。
- 这个工具迁移的是本机本地历史，不是官方云端账号历史。
- Codex 的本地数据格式未来可能变化；如果恢复后界面没有立刻刷新，重启 Codex。
- 如果你要把备份带到另一台电脑，先把 zip 拷过去，再用 `-BackupPath` 指向那个 zip。
