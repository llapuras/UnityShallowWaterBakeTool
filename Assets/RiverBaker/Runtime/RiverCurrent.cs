using UnityEngine;
using UnityEngine.Rendering;

namespace StoneRun {
    public sealed partial class StoneRunRiver {
        // One shared height/velocity/depth snapshot for all floating objects.
        Color[] currentPixels;
        int currentWidth, currentHeight, currentGeneration;
        float nextCurrentRead;
        bool currentReadPending;
        Texture2D currentStaging;
        internal Vector2 WaterExtent => Extent;

        void ReleaseCurrent() {
            currentGeneration++;
            currentPixels = null;
            currentReadPending = false;
            if (currentStaging) {
                if (Application.isPlaying) Destroy(currentStaging);
                else DestroyImmediate(currentStaging);
            }
            currentStaging = null;
        }

        void RefreshCurrent() {
            if (!surface || currentReadPending ||
                (currentPixels != null && Time.realtimeSinceStartup < nextCurrentRead)) return;
            float scale = Mathf.Min(1f, 512f / Mathf.Max(surface.width, surface.height));
            currentWidth = Mathf.Max(1, Mathf.RoundToInt(surface.width * scale));
            currentHeight = Mathf.Max(1, Mathf.RoundToInt(surface.height * scale));
            var copy = RenderTexture.GetTemporary(currentWidth, currentHeight, 0,
                RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            Graphics.Blit(surface, copy);
            nextCurrentRead = Time.realtimeSinceStartup + .075f;
            if (currentPixels != null && SystemInfo.supportsAsyncGPUReadback) {
                int generation = currentGeneration;
                currentReadPending = true;
                AsyncGPUReadback.Request(copy, 0, TextureFormat.RGBAFloat, request => {
                    try {
                        if (!this || generation != currentGeneration) return;
                        currentReadPending = false;
                        if (!request.hasError) request.GetData<Color>().CopyTo(currentPixels);
                    } finally { RenderTexture.ReleaseTemporary(copy); }
                });
                return;
            }
            // Seed immediately so a click or a mode change works on its first frame.
            var previous = RenderTexture.active;
            try {
                if (!currentStaging) currentStaging = new Texture2D(currentWidth, currentHeight,
                    TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
                RenderTexture.active = copy;
                currentStaging.ReadPixels(new Rect(0, 0, currentWidth, currentHeight), 0, 0, false);
                if (currentPixels == null) currentPixels = new Color[currentWidth * currentHeight];
                currentStaging.GetRawTextureData<Color>().CopyTo(currentPixels);
            } finally {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(copy);
            }
        }

        internal bool SampleCurrent(Vector2 position, out Color sample) {
            sample = default;
            Vector2 uv = position / Extent + Vector2.one * .5f;
            if (uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1 || !surface) return false;
            RefreshCurrent();
            if (currentPixels == null) return false;
            float x = Mathf.Clamp(uv.x * currentWidth - .5f, 0, currentWidth - 1);
            float y = Mathf.Clamp(uv.y * currentHeight - .5f, 0, currentHeight - 1);
            int left = (int)x, right = Mathf.Min(left + 1, currentWidth - 1);
            int lower = (int)y * currentWidth;
            int upper = Mathf.Min((int)y + 1, currentHeight - 1) * currentWidth;
            var a = Color.Lerp(currentPixels[lower + left], currentPixels[lower + right], x - left);
            var b = Color.Lerp(currentPixels[upper + left], currentPixels[upper + right], x - left);
            sample = Color.Lerp(a, b, y - (int)y);
            return true;
        }

        internal float BedHeight(Vector2 position) {
            var uv = position / Extent + Vector2.one * .5f;
            return ActiveBed.GetPixelBilinear(uv.x, uv.y).r;
        }

        internal float WaterClearance(Vector2 position) {
            if (!SampleCurrent(position, out var s)) return -100f;
            var uv = position / Extent + Vector2.one * .5f;
            var ground = ActiveBed.GetPixelBilinear(uv.x, uv.y);
            if (shapedBed && ground.a >= 100f) return -100f;
            return Mathf.Min(s.a, s.r - ground.r);
        }

        internal Vector2 FloatTravel(Vector2 position, Vector2 displacement, float radius) {
            // Test short segments against the live bed, sliding along a bank when possible.
            int count = Mathf.Clamp(Mathf.CeilToInt(displacement.magnitude /
                Mathf.Max(.035f, radius * .5f)), 1, 32);
            var step = displacement / count;
            for (int i = 0; i < count; i++) {
                if (CanFloatTo(position, step, radius)) position += step;
                else {
                    var x = new Vector2(step.x, 0);
                    var z = new Vector2(0, step.y);
                    if (CanFloatTo(position, x, radius)) position += x;
                    if (CanFloatTo(position, z, radius)) position += z;
                }
            }
            return position;
        }

        bool CanFloatTo(Vector2 origin, Vector2 step, float radius) {
            var target = origin + step;
            return WaterClearance(target) > .012f &&
                WaterClearance(target + step.normalized * radius * .65f) > .008f;
        }

        internal bool PickFruitWater(Ray worldRay, out Vector3 hit) {
            hit = default;
            var ray = new Ray(transform.InverseTransformPoint(worldRay.origin),
                transform.InverseTransformVector(worldRay.direction));
            if (ray.direction.y >= -.001f || !PickSurface(ray, out float t)) return false;
            for (int i = 0; i < 6; i++) {
                hit = ray.GetPoint(t);
                var p = new Vector2(hit.x, hit.z);
                if (!SampleCurrent(p, out var s)) return false;
                float error = s.r - hit.y;
                if (Mathf.Abs(error) < .012f) {
                    hit.y = s.r;
                    float distance = Vector3.Distance(worldRay.origin, transform.TransformPoint(hit));
                    return WaterClearance(p) > .015f &&
                        !Physics.Raycast(worldRay, Mathf.Max(0, distance - .015f),
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                }
                t += error / ray.direction.y;
                if (t < 0) return false;
            }
            return false;
        }
    }
}
