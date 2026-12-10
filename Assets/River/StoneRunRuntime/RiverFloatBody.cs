using UnityEngine;

namespace StoneRun.RuntimeDemo {
    [DisallowMultipleComponent, AddComponentMenu("Stone Run/River Float Body")]
    public sealed class RiverFloatBody : MonoBehaviour {
        [Min(1f), Tooltip("整个物体的平均密度，单位 kg/m³，包括内部空腔。")]
        public float density = 800f;
        [Min(0f), Tooltip("模型最长边的米数。0 表示使用 Fruit Library 的默认尺寸。")]
        public float diameterOverride;
    }
}
