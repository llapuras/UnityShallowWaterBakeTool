using System.Collections.Generic;
using UnityEngine;

namespace StoneRun.RuntimeDemo {
    internal sealed class RiverFruitDrops {
        sealed class Fruit {
            public Transform body;
            public Vector2 velocity;
            public float verticalSpeed, radius, halfHeight, density;
        }

        readonly StoneRunRiver river;
        readonly List<Fruit> fruits = new List<Fruit>();
        public RiverFruitDrops(StoneRunRiver river) { this.river = river; }

        public void Drop(Ray ray, FruitDropLibrary library) {
            if (!library || !river.PickFruitWater(ray, out var hit)) return;
            var prefab = library.ChooseModel();
            if (!prefab) return;
            var body = new GameObject(prefab.name + " (floating)").transform;
            body.SetParent(river.transform, false);
            var model = Object.Instantiate(prefab, body, false);
            model.transform.localPosition = Vector3.zero;
            model.SetActive(true);
            foreach (var rigidbody in model.GetComponentsInChildren<Rigidbody>(true)) rigidbody.isKinematic = true;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            if (!ModelBounds(body, model, out var bounds)) {
                Object.Destroy(body.gameObject);
                return;
            }
            var settings = model.GetComponentInChildren<RiverFloatBody>(true);
            float diameter = settings && settings.diameterOverride > 0f ? settings.diameterOverride : library.fruitDiameter;
            float scale = Mathf.Max(.02f, diameter) / Mathf.Max(.001f,
                Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z));
            model.transform.localScale *= scale;
            model.transform.localPosition = -bounds.center * scale;
            body.localPosition = hit + Vector3.up * (Mathf.Max(0, library.dropHeight) + bounds.extents.y * scale);
            body.localRotation = Quaternion.Euler(0, Random.Range(0, 360), 0);
            while (fruits.Count >= Mathf.Max(1, library.maxFruit)) Remove(0);
            fruits.Add(new Fruit { body = body, radius = Mathf.Max(.01f, bounds.extents.magnitude * scale * .7f),
                halfHeight = Mathf.Max(.005f, bounds.extents.y * scale),
                density = Mathf.Max(1f, settings ? settings.density : library.defaultDensity) });
        }

        static bool ModelBounds(Transform body, GameObject model, out Bounds bounds) {
            bool found = false;
            bounds = default;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>()) {
                if (!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
                var box = renderer.localBounds;
                var matrix = body.worldToLocalMatrix * renderer.localToWorldMatrix;
                for (int i = 0; i < 8; i++) {
                    var corner = new Vector3((i & 1) == 0 ? box.min.x : box.max.x,
                        (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z);
                    var point = matrix.MultiplyPoint3x4(corner);
                    if (found) bounds.Encapsulate(point);
                    else { bounds = new Bounds(point, Vector3.zero); found = true; }
                }
            }
            return found;
        }

        public void Update(float dt, float waterDensity) {
            for (int i = fruits.Count - 1; i >= 0; i--) {
                var fruit = fruits[i];
                if (!fruit.body) { fruits.RemoveAt(i); continue; }
                var local = fruit.body.localPosition;
                var position = new Vector2(local.x, local.z);
                if (!river.SampleCurrent(position, out var water)) continue;

                // Approximate displaced volume by the submerged fraction of the object's height.
                float bed = river.BedHeight(position);
                float half = fruit.halfHeight;
                float immersed = 0;
                float remaining = dt;
                while (remaining > 0f) {
                    float h = Mathf.Min(remaining, 1f / 120f);
                    remaining -= h;
                    immersed = Mathf.Clamp01((water.r - Mathf.Max(bed, local.y - half)) / (2f * half));
                    float acceleration = 9.81f * (Mathf.Max(1f, waterDensity) / fruit.density * immersed - 1f);
                    fruit.verticalSpeed = (fruit.verticalSpeed + acceleration * h) * Mathf.Exp(-5f * immersed * h);
                    local.y += fruit.verticalSpeed * h;
                    if (local.y < bed + half) {
                        local.y = bed + half;
                        fruit.verticalSpeed = Mathf.Max(0f, fruit.verticalSpeed);
                    }
                }
                if (immersed > 0f) {
                    bool grounded = local.y <= bed + half + .001f && fruit.verticalSpeed <= 0;
                    var current = river.simulate && !grounded && water.a > .008f ?
                        new Vector2(water.g, water.b) * river.flowSpeed : Vector2.zero;
                    fruit.velocity = Vector2.Lerp(fruit.velocity, current, 1 - Mathf.Exp(-8f * immersed * dt));
                    var step = fruit.velocity * dt;
                    if (step.y > 0 && position.y + step.y + fruit.radius >= river.WaterExtent.y * .5f) {
                        Remove(i); continue;
                    }
                    var next = river.FloatTravel(position, step, fruit.radius);
                    local.x = next.x; local.z = next.y;
                    local.y = Mathf.Max(local.y, river.BedHeight(next) + half);
                    float roll = (next - position).magnitude * 28f;
                    if (roll > .001f) {
                        var axis = new Vector3(step.y, 0, -step.x);
                        fruit.body.localRotation = Quaternion.AngleAxis(roll, axis) * fruit.body.localRotation;
                    }
                }
                fruit.body.localPosition = local;
            }
        }

        void Remove(int index) {
            if (fruits[index].body) Object.Destroy(fruits[index].body.gameObject);
            fruits.RemoveAt(index);
        }

        public void Clear() {
            for (int i = fruits.Count - 1; i >= 0; i--) Remove(i);
        }
    }
}
