# 日省 · Windows 原生版

每天两分钟，三句话把今天钉在时间里：**今天完成了什么、卡在哪里、明天做什么**。

这是「日省 · 每日总结」的 Windows 原生重构版（v2.0.0）：

- **纯原生桌面应用**：C# / WinForms 自绘界面，直接基于系统自带的 .NET Framework 4.x，不依赖 WebView、Electron、浏览器，也不启动任何本地网页服务。
- **单个 exe 即可运行**：`Rixing.exe` 约 230 KB，零外部依赖。
- **功能与数据逻辑完整保留**：每日总结、待办与计划流转、倒计时、连续记录、每日运势、周/月回顾、本地规则建议、云端 AI（OpenAI 兼容接口）、背景外观、Markdown / JSON 导出、JSON 恢复、提醒等。
- **数据仍在本机**：`%LOCALAPPDATA%\Rixing\`（与原网页版一致，升级不丢数据）。
- **图形化安装向导**：欢迎页 → 选择安装位置与快捷方式 → 安装进度 → 完成页，支持开始菜单/桌面快捷方式、标准卸载项与图形卸载程序。

## 发布产物（`release/`）

| 文件 | 说明 |
| --- | --- |
| `Rixing.exe` | 应用本体，单文件绿色版，双击即可运行 |
| `Rixing-Setup-2.0.0.exe` | 图形安装包（内嵌应用与卸载程序，约 430 KB） |
| `SHA256SUMS.txt` | 以上两个文件的 SHA-256 校验值 |

## 安装 / 卸载

**图形安装**：双击 `Rixing-Setup-2.0.0.exe`，按向导操作。

- 默认安装到 `%LOCALAPPDATA%\Programs\Rixing`，**只为当前用户安装，不需要管理员权限**。
- 可选创建「桌面快捷方式」与「开始菜单快捷方式」（开始菜单里同时提供卸载入口）。
- 在「设置 → 应用 → 已安装的应用」中显示为 **日省 · 每日总结**，可直接卸载。
- 安装包会结束正在运行的旧版程序并就地覆盖旧文件（兼容从 v1.x 网页包装版升级），记录数据不受影响。

**命令行**：

```bat
Rixing-Setup-2.0.0.exe /S                 :: 静默安装（默认目录 + 桌面/开始菜单快捷方式）
Rixing-Setup-2.0.0.exe /S /D=D:\Apps\Rixing /NOSTART /NODESKTOP
```

**卸载**：设置 → 应用 → 日省 · 每日总结 → 卸载；或运行安装目录下的 `Uninstall.exe`。

- 图形卸载会询问是否同时删除 `%LOCALAPPDATA%\Rixing` 里的记录与设置（默认**保留**）。
- 静默卸载：`Uninstall.exe /S`（保留记录）；`Uninstall.exe /S /PURGE`（连同记录一起删除）。

## 构建

只需要 Windows 自带的 .NET Framework 4.x 编译器（`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）与 Node.js，**无需联网、无需 npm install**。

```bat
node build.js        :: 完整构建：Rixing.exe + Uninstall.exe + 图形安装包 + SHA256SUMS.txt
node build.js app    :: 只编译应用，快速验证
```

产物输出到 `release/`，中间文件放在 `build/`。版本号在 `src/app/Logic.cs` 的 `Version = "v2.0.0"` 一处维护，安装包与卸载程序自动跟随。

## 工程结构

```
rixing-native/
├─ build.js                    构建脚本（csc 直接编译，不依赖 MSBuild）
├─ assets/rixing.ico           应用与安装包图标
├─ src/
│  ├─ app/                     应用本体（约 5000 行 C#）
│  │  ├─ Core.cs               JSON 门面、数据模型、本地存储（%LOCALAPPDATA%\Rixing）
│  │  ├─ Logic.cs              业务逻辑（由原 app.js 逐条移植：条目/计划/待办/倒计时/运势/回顾/导入导出）
│  │  ├─ Ai.cs                 OpenAI 兼容接口调用（SSE 流式）
│  │  ├─ Ui.cs                 调色板、字体、圆角卡片、矢量图标
│  │  ├─ Canvas.cs             自绘画布：输入同步、滚动、命中区、动画、彩蛋
│  │  ├─ Actions.cs            所有交互动作
│  │  ├─ MainForm.cs / Program.cs   窗口与单实例启动
│  │  └─ Views*.cs / Overlays.cs    首页、编辑器、详情、单日视图、查找/回顾、设置、抽屉与抽屉面板
│  ├─ setup/Setup.cs           图形安装向导（内嵌 payload.Rixing.exe 与 payload.Uninstall.exe）
│  └─ uninstall/Uninstall.cs   图形 / 静默卸载程序
├─ .github/workflows/build.yml 打 tag 自动构建并发布 GitHub Release
├─ RELEASE.md                  v2.0.0 发布说明
└─ release/                    构建产物
```

## 数据位置

| 路径 | 内容 |
| --- | --- |
| `%LOCALAPPDATA%\Rixing\data.json` | 总结条目、待办、倒计时、回顾记录 |
| `%LOCALAPPDATA%\Rixing\config.json` | 外观、AI、提醒、运势种子等设置 |
| `%LOCALAPPDATA%\Rixing\bg.jpg` | 自定义背景图（可选） |
| `%LOCALAPPDATA%\Programs\Rixing\` | 程序文件（默认安装目录，可自定义） |

数据写入采用「先写临时文件再原子替换」，并兼容原网页版留在 `%LOCALAPPDATA%\Rixing` 下的数据目录。

## 发布到 GitHub

推一个版本 tag 即可触发自动构建与 Release：

```bash
git tag v2.0.0
git push origin v2.0.0
```

工作流会运行 `node build.js`，上传 `Rixing.exe`、`Rixing-Setup-2.0.0.exe`、`SHA256SUMS.txt` 到对应 Release。

## License

MIT
