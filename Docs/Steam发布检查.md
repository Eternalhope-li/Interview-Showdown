# Steam 发行检查

检查日期：2026-12-18
工程：`G:\Interview-Showdown`
候选构建：`Builds\Windows\面试对决.exe`
版本：`1.0.0`

## 当前结论

当前目录中的 Windows x64 离线构建已经达到可上传 Steam Depot 的候选版本状态。它仍不是“已完成 Steamworks 接入”的版本：工程没有 Steam AppID、Steamworks SDK 初始化、成就映射、云存档或 Steam Overlay 专项验收。

## 候选构建

- 文件数：131
- 总大小：387,218,660 bytes
- `面试对决.exe`
  - 大小：666,624 bytes
  - SHA-256：`844121B5FAEEFCC112B1B1A500F613D8257C43ECB39B600AF085024B0F8370B7`
- `UnityPlayer.dll`
  - 大小：31,200,080 bytes
  - SHA-256：`B07814A510EEA3F8B66A25117AB602237037D74668E6CE1F8DE92F60C0EF28C4`
- `面试对决_Data\Managed\Assembly-CSharp.dll`
  - 大小：176,640 bytes
  - SHA-256：`DF7AB701166B8AFF5028CFB57AAF47AE5E0C5DAA7BC3EF3C0F785FC0248D9563`

Unity 2022.3.62f3c1 的干净构建结果为 `Succeeded`，编译及打包错误数为 0。

## 本轮补强的发行保护

- 牌局中使用退出按钮或按 ESC 会先打开确认层；确认继续后仍停留在原题，结算页仍可直接返回。
- 设置层、重置确认层和牌局退出确认层互斥；ESC 只关闭最上层，不会误退牌局。
- 应用失去焦点时静音并暂停音频，恢复焦点后声音恢复；游戏不在后台继续消耗。
- Windows 构建启用单实例，重复启动会退出第二个进程，不关闭正在运行的第一局。
- 中文界面内置 Noto Sans CJK SC，不再依赖目标电脑碰巧安装的中文字体；SIL OFL 1.1 许可证随工程保存。
- Windows EXE、任务栏和快捷方式使用已生成的应用图标，实测嵌入图标为游戏主视觉，不是 Unity 默认图标。
- 构建脚本会拒绝覆盖正在运行的构建，只清理受限的 `Builds\Windows` 目录，并在结束后检查关键运行文件。
- 核心规则、档案迁移、设置、内容、美术、音频、字体、图标和 Windows 策略自动校验全部通过。

## 实机回归

- `1920×1080` 全屏：首页、快速面试、简历揭示、牌局、设置、退出确认、出牌反馈、追问与返回首页正常。
- `1280×800` 窗口：首页、简历揭示、牌局、设置和退出确认无遮挡或截断；验收后已恢复并保存为 `1920×1080` 全屏。
- 鼠标拖牌：A 牌拖向面试官后成功出牌，录用/可信/诚信、当场追问、面试官反馈和新回合手牌同步更新。
- 键盘 ESC：真实按键先打开退出确认，再按只关闭确认层；牌局未被误退。
- 设置 ESC：只关闭设置层，不弹退出确认，原题状态保留。
- 单实例：第二次启动在 4 秒内退出，第一个进程继续响应，系统中只保留一个游戏进程。
- 焦点恢复：最小化再恢复后仍停留原题且正常响应。
- 运行日志：最终 `Player.log` 无 Exception、NullReference、Shader error 或构建资源加载错误。

## 上传 Steam 前仍需完成

这些事项需要 Steamworks 账号或发行决定，不能在缺少凭据时伪造为“已完成”。

1. 在 Steam Direct 完成发行商资料、税务/银行信息并取得 AppID。
2. 建立 Windows Depot，使用 SteamPipe 上传 `Builds\Windows` 内容，并在 Steam 客户端实测安装、启动、更新和卸载。
3. 决定是否实现 Steam 成就、云存档与 Overlay 专项验收。成就必须先冻结清单与解锁规则；云存档不能只复制本地 JSON，还需要冲突合并和损坏恢复策略。
4. 准备商店页名称、短描述、长描述、标签、胶囊图、至少一组实机截图、预告片和内容调查。
5. 完成 Steam 商店页与候选构建的 Valve 审核。没有 AppID 和发行账号时无法完成这一步。
6. 对最终 Depot 做一次干净电脑验收，至少覆盖无 Unity、无中文字体、标准用户权限和常见 DPI。

## 非阻塞风险与建议

- EXE 当前没有 Authenticode 数字签名，Windows 文件版本资源仍为 Unity 默认值。Steam 分发通常不要求签名；如果另发官网安装包，建议补受信任证书签名，并让构建流程写入产品版本资源。
- 当前只制作并验收 Windows x64；没有 Linux 原生包、手柄完整导航或 Steam Deck 专项验证。`1280×800` 布局已经通过，不等同于 Deck Verified。
- 16 小时是内容量估算，尚无大样本真人首通时长；144 关复用 60 道主问题是长期重复感的主要风险。
- 局中退出不保存本局，但界面已经明确警告；长期战役进度、档案和设置不受影响。若要在商店页宣传“随时续玩”，需要先实现完整局状态断点。
- 当前界面中文硬编码，适合先发行简体中文版本；增加语言前应先抽离文本表。

## 回退资料

本轮修改前源码备份位于：

`G:\Interview-Showdown\Backups\steam-readiness-source-20261218`

自动验证命令：

```powershell
pwsh -NoProfile -ExecutionPolicy Bypass -File .\Tools\test_core.ps1
pwsh -NoProfile -ExecutionPolicy Bypass -File .\Tools\verify_project.ps1
pwsh -NoProfile -ExecutionPolicy Bypass -File .\Tools\build_windows.ps1
```
