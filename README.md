# River Baker · Unity 浅水方程烘焙工具

[English](README.en.md)

![Unity 中的 River Baker 工具与 StoneRun 河流场景](docs/river-baker.png)

在 Unity 中画出河道，利用 GPU 模拟水流绕过岩石时的水面起伏和泡沫。可以将某一帧导出为独立水面，也可以把连续变化烘焙成循环动画，在场景中对比实时模拟和烘焙效果。

## Demo 展示

用 Unity Hub 打开项目根目录，建议使用 Unity 2022.3.34f1c1、URP 14.0.11 和支持 Compute Shader 的显卡。三个示例都可以直接运行。

- [StoneRun](Assets/River/StoneRun/StoneRun.unity) · 岩石密布的小溪，适合近看水流分叉和泡沫，建议从这里开始。
- [StoneRunRuntime](Assets/River/StoneRunRuntime/StoneRunRuntime.unity) · 实时编辑石头，观察河道改动对水流的影响。
- [LongBend](Assets/River/LongBend/LongBend.unity) · 多弯道的长河，适合观察水流经过连续弯道时的变化。

打开场景，点击 **Play**。按 **1** 用鼠标左键扰动水面，按 **2** 用 WASD 控制小球，按 **3** 让小球顺流漂移。鼠标右键旋转视角，中键平移，滚轮缩放，Home 重置视角。

### StoneRunRuntime · 可编辑的石头

河道里的 195 块石头都能独立移动、旋转和缩放。动图中，大石头抬起后水流穿过原位，放回河中央后水流再次分叉。这个过程无需重新烘焙河床。

![抬起石头再放回河道，水流随之分叉](docs/stonerun-runtime.gif)

在 Scene 里展开 `Stone Run Runtime → Rocks (195)`，选中一块石头即可编辑。在 Game 里按住 **Shift + 鼠标左键** 可以拖动石头。每块石头的 **Blocks Water** 开关和 **Obstruction** 滑块分别控制是否挡水和挡水程度。

### StoneRunRuntime · 投放漂浮物

运行 StoneRunRuntime，在 Game 视图按 **4**（或点击 **Fruit [4]**），再用**鼠标左键点击河面**。每点一次，就有一个随机水果从点击处上方落下。试试点在同一块石头的两侧，观察水流把水果分别带向哪里。

![水果落入河中，随水流从岩石两侧漂过](docs/fruit-drift.gif)

默认可投放苹果、梨、柠檬和芒果。选中 `StoneRunFruit` 配置资产，把模型或 Prefab 拖进 **Fruit Models** 数组，就能投放自己的物体。在 Prefab 的 **River Float Body → Density** 中可调整平均密度。默认水密度为 1000 kg/m³，物体密度较低时会浮起，较高时会下沉。

## 快速上手

1. 打开 StoneRun，退出 Play 模式，选择 **Tools → River Baker**。
2. 在「单帧导出」中将场景里的 **Stone Run** 拖到「目标河流」，点击「播放」，等水流稳定后暂停。
3. 点击「烘焙并切换」查看当前帧的烘焙效果。选择「实时模拟」可继续模拟。
4. 如果需要循环动画，切到「动画烘焙」，设置循环时长和每秒采样数，点击「录制并切换到动画」。

**自己画河道**　进入「河道烘焙」，点击「＋ 新建」，在 Scene 视图从上游到下游依次点出河道中心线。按 Esc 结束，再点击「烘焙河床与水面」。

[详细操作与贴图说明](Assets/RiverBaker/README.md) · [第三方声明](Assets/RiverBaker/ThirdPartyNotices.md)
