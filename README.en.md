<h1 align="center">River Baker</h1>
<p align="center"><strong>Shallow water simulation and baking for Unity</strong></p>
<p align="center">Shape a river, move rocks to split the current, and drop objects into the water to see where they drift. Bake a single frame or a looping animation for your scene.</p>
<p align="center"><a href="#demos">Demos</a> · <a href="#quick-start">Quick start</a> · <strong>English</strong> · <a href="README.md">中文</a></p>

![The River Baker window and the StoneRun scene in Unity](docs/river-baker.png)

## Demos

Open the project folder in Unity Hub. The examples use Unity 2022.3.34f1c1, URP 14.0.11, and a GPU that supports compute shaders.

| Scene | What to try |
| --- | --- |
| [StoneRun](Assets/River/StoneRun/StoneRun.unity) | Watch foam form where the current splits around closely spaced rocks. |
| [StoneRunRuntime](Assets/River/StoneRunRuntime/StoneRunRuntime.unity) | Move individual rocks and drop fruit to see how the local current changes. |
| [LongBend](Assets/River/LongBend/LongBend.unity) | Follow the water through a succession of bends. |

Press **Play**. Press **1** and left-click to disturb the surface, **2** to steer the ball with **WASD**, or **3** to drift with the current. Right-drag to orbit, middle-drag to pan, scroll to zoom, and press **Home** to reset the view.

### Move the rocks

Each of the 195 rocks in StoneRunRuntime can be moved, rotated, and scaled independently. Lift a rock to let water through, then lower it to split the current again. The riverbed updates as you edit.

![Water flows through the gap when a rock is lifted and divides again when it is lowered](docs/stonerun-runtime.gif)

In the Hierarchy, expand **Stone Run Runtime → Rocks (195)** to select a rock. During Play, hold **Shift** and left-drag a rock in the Game view. Its **Blocks Water** toggle enables obstruction, and **Obstruction** adjusts how much of its height affects the water.

### Drop floating objects

In StoneRunRuntime, press **4** or click **Fruit [4]**, then **left-click the water**. Each click drops a random fruit above that point. Drop one on each side of a rock and watch the currents carry them apart.

![Fruit falls into the river and drifts around the rocks](docs/fruit-drift.gif)

The sample includes an apple, pear, lemon, and mango. Add your own models or prefabs to **Fruit Models** on the `StoneRunFruit` asset. Set **River Float Body → Density** on a prefab to change its buoyancy. With the default water density of 1,000 kg/m³, objects with a lower average density float and denser objects sink.

## Quick start

1. Open StoneRun, exit Play mode, and choose **Tools → River Baker**.
2. In **单帧导出** (single-frame export), drag **Stone Run** from the Hierarchy into **目标河流**. Click **播放** and pause when the flow looks right.
3. Click **烘焙并切换** to preview the baked frame. Select **实时模拟** to return to the live simulation.
4. For a loop, open **动画烘焙**, set the duration and sample rate, then click **录制并切换到动画**.

To draw your own river, open **河道烘焙** and click **＋ 新建**. In the Scene view, place points along the centerline from upstream to downstream. Press **Esc** to finish, then click **烘焙河床与水面**.

[Tool and texture reference (Chinese)](Assets/RiverBaker/README.md) · [Third-party notices](Assets/RiverBaker/ThirdPartyNotices.md)
