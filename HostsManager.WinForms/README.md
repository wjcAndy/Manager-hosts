# Windows Hosts 管理器（WinForms）

这是原 `Manage-Hosts.ps1` 的 C# 窗口版本，提供以下功能：

- 表格显示当前有效 Hosts 记录
- 从程序目录下的 `hosts.txt` 批量导入
- 手动添加一条或多条记录
- 删除选中记录、按 IP 删除、按域名关键词删除
- 清理空行和行首尾空白
- 修改前自动备份，保留最近 3 个备份
- 选择备份并还原
- 刷新 DNS 缓存
- 通过应用清单自动申请管理员权限

## 开发环境

安装 .NET 8 SDK，然后在当前项目目录执行：

```powershell
dotnet run
```

程序需要修改系统 Hosts 文件，因此启动时会弹出 UAC 提示。

## 发布为单个 EXE

执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

发布结果位于上级目录的 `dist` 文件夹：

```text
dist\
├─ HostsManager.exe
├─ hosts.txt
└─ hosts_backups\
```

这是面向 64 位 Windows 的自包含发布，目标机器无需另装 .NET Runtime。
