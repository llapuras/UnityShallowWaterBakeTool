using UnityEngine;

namespace StoneRun.RuntimeDemo {
    public sealed class FruitDropLibrary : ScriptableObject {
        [Tooltip("每次点击随机选一个模型或 Prefab。空槽位会被跳过。")]
        public GameObject[] fruitModels;
        [Min(1f), Tooltip("水的密度，单位 kg/m³。淡水约为 1000。")]
        public float waterDensity = 1000f;
        [Min(1f), Tooltip("未添加 River Float Body 的模型使用此密度，单位 kg/m³。")]
        public float defaultDensity = 800f;
        [Min(.02f)] public float fruitDiameter = .22f;
        [Min(0f)] public float dropHeight = 1.15f;
        [Min(1)] public int maxFruit = 32;

        public GameObject ChooseModel() {
            GameObject selected = null;
            int count = 0;
            if (fruitModels != null)
                foreach (var model in fruitModels)
                    if (model && Random.Range(0, ++count) == 0) selected = model;
            return selected;
        }
    }
}
