# River Baker · Unity 浅水方程烘焙工具

## StoneRunRuntime · 移动石头，实时改变水流

河道里的 **195 块石头都能单独编辑**。把大石头抬出水面，水流会穿过它原来的位置。再把它放回河中央，水流会向两侧分开，泡沫也会跟着改变。整个过程无需重新烘焙河床。

![在 Unity 中抬起大石头再放回河道，水流随之重新分叉](docs/stonerun-runtime.gif)

打开 [StoneRunRuntime 场景](Assets/River/StoneRunRuntime/StoneRunRuntime.unity)，试试下面两种操作。

- **在 Scene 里编辑**　展开 Hierarchy 中的 `Stone Run Runtime → Rocks (195)`，选中任意石头，用 Transform 移动、旋转或缩放。想保留布局，请在退出 Play 后编辑并保存场景。
- **在 Game 里拖动**　点击 **Play**，按住 **Shift + 鼠标左键** 拖动石头，观察它下游的水流和泡沫。

每块石头都有独立的 `River Stone` 组件。取消勾选 **Blocks Water** 可以让水穿过石头，同时保留模型。把 **Obstruction** 从 0 调到 1，可以逐渐增加石头参与挡水的高度。

## Demo 关卡

用 Unity Hub 打开项目根目录，建议使用 Unity 2022.3.34f1c1、URP 14.0.11 和支持 Compute Shader 的显卡。三个示例都可以直接运行。

- [StoneRun](Assets/River/StoneRun/StoneRun.unity) · 岩石密布的小溪，适合近看水流分叉和泡沫，建议从这里开始。
- [StoneRunRuntime](Assets/River/StoneRunRuntime/StoneRunRuntime.unity) · 实时编辑石头，观察河道改动对水流的影响。
- [LongBend](Assets/River/LongBend/LongBend.unity) · 多弯道的长河，适合观察水流经过连续弯道时的变化。

打开场景，点击 **Play**。按 **1** 用鼠标左键扰动水面，按 **2** 用 WASD 控制小球，按 **3** 让小球顺流漂移。鼠标右键旋转视角，中键平移，滚轮缩放，Home 重置视角。

## 河流烘焙

![Unity 中的 River Baker 工具与 StoneRun 河流场景](docs/river-baker.png)

在 Unity 中画出河道，利用 GPU 模拟水流绕过岩石时的水面起伏和泡沫。可以将某一帧导出为独立水面，也可以把连续变化烘焙成循环动画，在场景中对比实时模拟和烘焙效果。

1. 打开 StoneRun，退出 Play 模式，选择 **Tools → River Baker**。
2. 在「单帧导出」中将场景里的 **Stone Run** 拖到「目标河流」，点击「播放」，等水流稳定后暂停。
3. 点击「烘焙并切换」查看当前帧的烘焙效果。选择「实时模拟」可继续模拟。
4. 如果需要循环动画，切到「动画烘焙」，设置循环时长和每秒采样数，点击「录制并切换到动画」。

**自己画河道**　进入「河道烘焙」，点击「＋ 新建」，在 Scene 视图从上游到下游依次点出河道中心线。按 Esc 结束，再点击「烘焙河床与水面」。

[详细操作与贴图说明](Assets/RiverBaker/README.md) · [第三方声明](Assets/RiverBaker/ThirdPartyNotices.md)
