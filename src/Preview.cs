using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace WKConsolePlus
{
    // Renders item prefabs to small point-filtered textures with a private camera.
    // Only mesh renderers are copied (no scripts run), far away from the level so the game camera never sees them.
    internal static class Preview
    {
        static readonly Dictionary<string, RenderTexture> cache = new Dictionary<string, RenderTexture>();
        static readonly Queue<(GameObject prefab, Card card)> queue = new Queue<(GameObject, Card)>();
        static Camera cam;
        static Transform rig;
        static Light sun;
        static readonly Vector3 Far = new Vector3(30000, 30000, 30000);
        static readonly Vector3 CamDir = new Vector3(0.7f, 0.5f, -1f).normalized; // preview camera direction
        // The lemon roach's authored root is pitched (it lies on its side): shown standing, like the rest.
        static readonly HashSet<string> IgnoreRoot = new HashSet<string> { "Denizen_Roach_Lemon" };
        public static bool IgnoresRoot(string name) => IgnoreRoot.Contains(name);
        // Computers and filing cabinets are modelled Z-up (their root tilt stands them up), so their front is the horizontal -Y.
        // Everything else faces +Z (Unity convention).
        public static Vector3 LocalFront(string name) => name.Contains("Computer") || name.Contains("FilingCabinet") ? Vector3.down : Vector3.forward;
        // Effect meshes (laser sights are ~47 m beams in the asset) would stretch the framing far beyond the model.
        static bool IsEffect(Transform t) => t.name.StartsWith("FX_") || t.name.Contains("Lasersight");

        // Turns the front (horizontal part) towards the preview camera, a little to the left:
        // a face turned exactly into the camera looks flat.
        const float SideTurn = 25f;
        static float FacingYaw(Vector3 front)
        {
            Vector3 f = Vector3.ProjectOnPlane(front, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            return Vector3.SignedAngle(f, Quaternion.AngleAxis(SideTurn, Vector3.up) * Vector3.ProjectOnPlane(CamDir, Vector3.up), Vector3.up);
        }
        static bool running;
        static int ok, blank, nomesh, failed;

        public static RenderTexture Cached(string key) => cache.TryGetValue(key, out var rt) ? rt : null;

        public static void Clear() => queue.Clear();

        public static void Enqueue(GameObject prefab, Card card)
        {
            queue.Enqueue((prefab, card));
            if (running) return;
            running = true;
            Plugin.Instance.StartCoroutine(Run());
        }

        static IEnumerator Run()
        {
            while (queue.Count > 0)
            {
                for (int i = 0; i < 4 && queue.Count > 0; i++) // a few per frame, no hitch
                {
                    var (prefab, card) = queue.Dequeue();
                    if (prefab == null) continue;
                    if (!cache.TryGetValue(prefab.name, out var rt))
                    {
                        rt = RenderOne(prefab);
                        if (rt != null) cache[prefab.name] = rt;
                    }
                    if (rt != null && card != null) card.SetPreview(rt);
                }
                yield return null;
            }
            running = false;
            Plugin.Log.LogInfo($"Item 3D previews: {ok} rendered, {blank} blank (2D sprite kept), {nomesh} without meshes (2D sprite kept), {failed} failed");
        }

        static bool IsBlank(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = prev;
            bool any = false;
            foreach (var c in tex.GetPixels32()) if (c.a > 12) { any = true; break; }
            Object.Destroy(tex);
            return !any;
        }

        // Camera and meshes are separate objects: moving the camera must never move the models.
        static void EnsureRig()
        {
            if (cam != null) return;
            var holder = new GameObject("WKConsolePlus_PreviewRig");
            Object.DontDestroyOnLoad(holder);
            holder.transform.position = Far;
            rig = holder.transform;
            var camGo = new GameObject("WKConsolePlus_PreviewCam");
            Object.DontDestroyOnLoad(camGo);
            cam = camGo.AddComponent<Camera>();
            cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.fieldOfView = 30f; cam.allowHDR = false; cam.allowMSAA = false; cam.useOcclusionCulling = false;
            // Own light, enabled only while we render, so the game's lighting is never changed.
            var sunGo = new GameObject("WKConsolePlus_PreviewSun");
            Object.DontDestroyOnLoad(sunGo);
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.2f; sun.shadows = LightShadows.None; sun.enabled = false;
        }

        // Item materials are Bakery-lit: they need baked light maps our copies do not have, so they render black.
        // Plain lit copies (main texture and color only) show the shape under our own light instead. Sprites/Default (unlit) is the last resort.
        static Shader litShader;
        static bool warnedNoShader;
        static Material[] Lit(Material[] src, List<Material> temps)
        {
            litShader ??= Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse") ?? Shader.Find("Sprites/Default");
            if (litShader == null)
            {
                if (!warnedNoShader) { warnedNoShader = true; Plugin.Log.LogWarning("No lit shader found: item previews keep their original materials"); }
                return src;
            }
            var res = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var c = new Material(litShader);
                temps.Add(c);
                var m = src[i];
                if (m != null)
                {
                    if (m.HasProperty("_MainTex")) c.mainTexture = m.mainTexture;
                    if (m.HasProperty("_Color")) c.color = m.color;
                }
                res[i] = c;
            }
            return res;
        }

        static bool ActiveChain(Transform t, Transform root)
        {
            for (; t != null; t = t.parent) { if (!t.gameObject.activeSelf) return false; if (t == root) break; }
            return true;
        }

        static RenderTexture RenderOne(GameObject prefab)
        {
            GameObject clone = null;
            var temps = new List<Material>(); // lit copies, destroyed after the render
            var tempMeshes = new List<Mesh>(); // baked skinned meshes, destroyed after the render
            try
            {
                EnsureRig();
                clone = new GameObject("p");
                clone.transform.SetParent(rig, false);
                var root = prefab.transform;
                bool ignoreRoot = IgnoresRoot(prefab.name);
                Matrix4x4 toRoot = ignoreRoot ? root.worldToLocalMatrix : Matrix4x4.identity; // children relative to the root, without its tilt
                int n = 0;
                foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || mf.sharedMesh == null || !mr.enabled || IsEffect(mf.transform) || !ActiveChain(mf.transform, root)) continue;
                    var g = new GameObject("m");
                    g.transform.SetParent(clone.transform, false);
                    var m = toRoot * mf.transform.localToWorldMatrix; // asset space: keeps the prefab root's own rotation (its authored pose)
                    g.transform.localPosition = m.GetColumn(3);
                    g.transform.localRotation = m.rotation;
                    g.transform.localScale = m.lossyScale;
                    g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    g.AddComponent<MeshRenderer>().sharedMaterials = Lit(mr.sharedMaterials, temps);
                    n++;
                }
                foreach (var sk in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (sk.sharedMesh == null || !sk.enabled || IsEffect(sk.transform) || !ActiveChain(sk.transform, root)) continue;
                    // The pose the game shows (bones included). The bind-pose mesh alone is misplaced for many denizens.
                    var baked = new Mesh();
                    try { sk.BakeMesh(baked); } catch (System.Exception) { baked = null; }
                    if (baked != null) tempMeshes.Add(baked);
                    var mesh = baked != null && baked.vertexCount > 0 ? baked : sk.sharedMesh;
                    var g = new GameObject("s");
                    g.transform.SetParent(clone.transform, false);
                    var m = toRoot * sk.transform.localToWorldMatrix;
                    g.transform.localPosition = m.GetColumn(3);
                    g.transform.localRotation = m.rotation;
                    g.transform.localScale = m.lossyScale;
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    g.AddComponent<MeshRenderer>().sharedMaterials = Lit(sk.sharedMaterials, temps);
                    n++;
                }
                if (n == 0) { nomesh++; return null; }
                Vector3 localFront = LocalFront(prefab.name);
                Vector3 front = ignoreRoot ? localFront : root.TransformDirection(localFront);
                clone.transform.rotation = Quaternion.AngleAxis(FacingYaw(front), Vector3.up); // front towards the camera, a little to the left
                Bounds b = default; bool first = true;
                foreach (var r in clone.GetComponentsInChildren<Renderer>())
                { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                float radius = Mathf.Max(b.extents.magnitude, 0.001f);
                float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
                var dir = CamDir;
                cam.transform.position = b.center + dir * dist;
                cam.transform.LookAt(b.center);
                cam.nearClipPlane = Mathf.Max(0.01f, dist - radius * 1.5f);
                cam.farClipPlane = dist + radius * 2f;
                var rt = new RenderTexture(128, 128, 16, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
                cam.targetTexture = rt;
                sun.transform.rotation = Quaternion.LookRotation(-dir); // light comes from the camera side
                sun.enabled = true;
                cam.Render();
                sun.enabled = false;
                cam.targetTexture = null;
                if (IsBlank(rt)) { blank++; rt.Release(); return null; } // nothing visible: keep the 2D sprite
                ok++;
                return rt;
            }
            catch (System.Exception e)
            {
                failed++;
                Plugin.Log.LogWarning("Preview failed for " + prefab.name + ": " + e.Message);
                return null;
            }
            finally { if (clone != null) Object.DestroyImmediate(clone); foreach (var t in temps) Object.DestroyImmediate(t); foreach (var mm in tempMeshes) Object.DestroyImmediate(mm); }
        }
    }
}
