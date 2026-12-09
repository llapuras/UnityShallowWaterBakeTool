# UnityShallowWaterBakeTool

在 Unity 场景中绘制河道曲线，采样地形和碰撞体，运行 GPU 浅水模拟，再把指定模拟步保存成可独立渲染的水面。

## 直接体验关卡

LongBend 的 Channel.asset 使用 Unity 原生二进制格式，保留完整精度。请保持此文件为二进制格式，强制转成 YAML 会使文件超过 GitHub 单文件限制。

在 Project 窗口打开任一场景，点击 Play 进入小球模式。按 3 顺流漂移，按 1 切换到点水模式。

| 关卡 | 场景文件 | 模拟分辨率 |
| --- | --- | --- |
| StoneRun · 小河 | `Assets/River/StoneRun/StoneRun.unity` | 256 × 512 |
| LongBend · 多弯道大河 | `Assets/River/LongBend/LongBend.unity` | 1232 × 3688 |

两个关卡共用 StoneRun 目录中的河岸材质、纹理和着色器。关卡使用已烘焙的 Unity 资产，无需安装 Houdini。

## 开始使用

1. 在 Unity Hub 添加仓库根目录。开发环境为 Unity 2022.3.34f1c1、URP 14.0.11，需要支持 Compute Shader 的显卡。
2. 打开空场景或自己的场景，从 **Tools → River Baker → 河道烘焙** 选择「新建」。
3. 在 Scene 中从上游到下游点出河道。空场景可关闭「落点贴合场景」，用默认水深测试。按 Esc 结束绘制。
4. 点「烘焙河床与水面」，再到「单帧导出」播放、暂停和导出。场景中没有不透明背景时，建议在水面下方放一块平面来观察折射效果。

[操作手册与贴图通道](Assets/RiverBaker/README.md) · [第三方声明](Assets/RiverBaker/ThirdPartyNotices.md)

## 实时交互

烘焙后进入 Play 模式，使用屏幕左上角按钮或数字键切换。请确保场景有 MainCamera，或在水面组件的 View 中指定相机。

| 模式 | 操作 |
| --- | --- |
| 1 · Pointer | 鼠标左键点水，拖动制造扰动 |
| 2 · Ball | 第三人称跟随，WASD 移动，R / F 升降，空格跳跃 |
| 3 · Drift | 顺流漂移，保留手动控制与跳跃 |

鼠标右键旋转，中键平移，滚轮缩放，Home 重置视角。使用 Unity 旧版 Input Manager 或 Both。交互依赖实时求解器，单帧导出的静态 Prefab 只播放材质动画。

## 迁移

将整个 `Assets/RiverBaker` 及其 .meta 文件复制到 URP 工程，保持目录不变。在 URP 设置中开启 **Depth Texture** 和 **Opaque Texture**。仓库的 `Assets/Settings` 是本工程的渲染配置，迁移时可沿用目标工程的配置。若已安装旧版 StoneRun 或 RiverBaker，请先处理同名脚本和着色器。

默认输出 `Assets/RiverBakes` 已加入 Git 忽略清单。需要随场景提交烘焙结果时，请改用受版本控制的输出目录，或调整 .gitignore。

## 批处理检查

在工程关闭时运行下列命令。将 Unity.exe 替换为编辑器路径，在仓库根目录执行。

```powershell
Unity.exe -batchmode -force-d3d11 -projectPath "$PWD" -executeMethod StoneRun.EditorTools.RiverBakeCheck.Run -logFile check.log
```

检查会新建临时场景、生成河道、运行 90 步并导出资产，成功时日志包含 `RIVER_CHECK_PASS`。生成物放在 `Assets/RiverBakes/Checks`。
