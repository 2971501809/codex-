# Codex历史同步工具

一个可直接双击使用的 Windows 小工具，用来把本机 Codex 的历史会话、归档、自动化、记忆和本地状态迁移到当前账号环境里。

适合这些场景：

- 旧号切到新号，但还想继续沿用这台电脑上的工作历史
- 重装、换号或迁移前，先做一份可恢复的本地备份
- 只迁移工作上下文，不复制旧账号登录状态

## 直接使用

仓库里已经带了可执行文件：

- `CodexHistorySync.exe`

双击打开后可以直接使用这几个按钮：

- `查看状态`
- `备份历史`
- `恢复到当前账号`
- `打开备份目录`

推荐迁移流程：

1. 在旧账号下点击 `备份历史`
2. 退出旧账号并登录新账号
3. 完全关闭 Codex
4. 再次打开本工具并点击 `恢复到当前账号`
5. 重新打开 Codex

## 默认备份位置

```text
桌面\CodexHistoryBackups
```

## 安全边界

工具默认不会迁移这些内容：

- `auth.json`
- `cap_sid`
- `installation_id`
- `.sandbox-secrets`
- `.sandbox`
- `.sandbox-bin`
- `.tmp`
- `tmp`
- `config.toml`

也就是说，它迁移的是本机历史和上下文，不会复制旧账号的登录凭据、安装身份或沙盒密钥。

恢复前，工具会自动对当前 Codex 本地目录做一次安全备份，防止误覆盖。

## 源码

主程序源码：

- `CodexHistorySyncApp.cs`

原型脚本和兼容文件：

- `CodexHistorySync.ps1`
- `backup-codex-history.bat`
- `restore-codex-history-to-new-account.bat`
- `codex-history-status.bat`

## 说明

- 这是本地工具，不是官方云同步
- 如果恢复后界面没有立即刷新，重启 Codex 即可
- Windows 可能提示“未知发布者”，因为这是本地编译、未做代码签名的 exe
