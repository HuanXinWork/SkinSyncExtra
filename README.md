# SkinSyncExtra

《Casualties: Unknown》（未知伤亡）的 [SkinSync](https://github.com/Bytechey/SkinSync) 独立视觉与台词扩展模组，当前版本 `1.0.0`。

本模组硬依赖 `SkinSync >= 1.2.10`（GUID：`com.Bytechey.skinsync`），全程通过 Harmony 与反射注入 `SkinSyncMod.dll`，使用独立配置文件（`BepInEx/config/com.huanxin.skinsync.extra.cfg`），不修改或污染 `SkinSync` 主模组。

## 核心功能

1. **主界面与选角立绘 + 6 姿态 FK 自动组装**
   - 支持皮肤目录 `Menu/` 下的自定义眨眼 3 帧主界面立绘、选角槽位立绘与多语言角色简介（`Menu/menu.json`）。
   - 无自定义 `Menu/` PNG 时，自动根据当前皮肤肢体、翅膀、配件与 `baseSizes.json` 进行 2D FK 组装，并兼容 `SkinSync v1.2.10` 无前缀通用贴图名。
2. **医疗面板（WoundView）增强与共享模态 RGB 调色盘**
   - 支持 `woundview.json` / `WoundView/woundview.json` 自定义终端 4 色、物种名与彩色肌肉保留；无自定义医疗贴图时可按头部轮廓与翅膀自动生成原版黑白红风格白色剪影。
   - 内置 7 套配色预设、「一键匹配当前皮肤色」、「恢复原版绿」与纯 `GUI.BeginGroup` 共享 HSV+Hex 调色盘浮层（兼容 `CuSaveManager` 内嵌模式，无双窗口焦点冲突）。
3. **自定义角色台词配置与联机同步**
   - 支持皮肤目录 `dialogue.json`（替换/追加模式、物种与多语言覆盖、字幕颜色、满嘴/水下扭曲字符、暂停语录）与游戏原话对照、折叠搜索、行内编辑和模板导出。
   - 编辑保存后自动失效打包缓存并通知 `SkinSync` 广播新内容哈希；装有 `SkinSync >= 1.2.11` 的联机主机/专属服可完整中继 `dialogue.json` 与 `woundview.json`。
4. **面板交互增强**
   - 将当前皮肤页签的配件列表收纳为支持关键词搜索与「仅看已启用」筛选的大折叠区，并适配 `CuSaveManager` 内嵌窄栏布局与 `Esc` 优先关闭调色盘。

## 安装

1. 确保已安装 **BepInEx 5** 以及 **`SkinSync >= 1.2.10`**（联机同步 `dialogue.json` / `woundview.json` 建议 `SkinSync >= 1.2.11`）。
2. 从 [Releases](https://github.com/HuanXinWork/SkinSyncExtra/releases) 下载压缩包直接解压到游戏根目录，或将 `SkinSyncExtra.dll` 放入 `BepInEx/plugins/SkinSyncExtra/`。

## 从源码构建

仓库 `references/` 已内置脱壳引用桩，安装 .NET 8 SDK 后即可直接构建：

```powershell
dotnet build SkinSyncExtra.csproj -c Release
```

打包标准发布资产（Release + Debug + SHA256SUMS）：

```powershell
pwsh -NoProfile -File .github/scripts/package-release.ps1
```
