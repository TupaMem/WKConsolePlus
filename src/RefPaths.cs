using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;

namespace WKConsolePlus
{
    // Objects that no list names (Teeth, the game's pixel font). The base asset database references them through its
    // levels and UI (RefPathTable). Following those references makes Unity load each object on the way, and nothing else.
    // An entry that cannot be followed is logged once and skipped.
    internal static class RefPaths
    {
        static readonly Dictionary<string, string> paths = new Dictionary<string, string>();
        static readonly List<string> fontNames = new List<string>();
        static readonly Dictionary<string, UnityEngine.Object> found = new Dictionary<string, UnityEngine.Object>();
        static readonly HashSet<string> failed = new HashSet<string>();
        static bool built, teethLogged;

        // The object for an entry name, or null.
        public static UnityEngine.Object Find(string name, WKAssetDatabase root)
        {
            Build();
            if (found.TryGetValue(name, out var obj)) return obj;
            if (root == null || failed.Contains(name) || !paths.TryGetValue(name, out var path)) return null;
            object cur = root;
            try
            {
                foreach (var step in path.Split('|'))
                {
                    cur = Step(cur, step);
                    if (cur == null) break;
                }
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning("RefPaths: " + name + " failed: " + e.Message);
                cur = null;
            }
            obj = cur as UnityEngine.Object;
            if (obj == null)
            {
                failed.Add(name);
                Plugin.Log.LogWarning("RefPaths: no object for " + name);
                return null;
            }
            found[name] = obj;
            return obj;
        }

        // A font asset from the table: the entry named exactly, else the first whose name contains the wanted text.
        public static TMP_FontAsset FontAsset(string wanted, WKAssetDatabase root)
        {
            Build();
            string key = fontNames.Find(n => string.Equals(n, wanted, System.StringComparison.OrdinalIgnoreCase))
                ?? fontNames.Find(n => n.IndexOf(wanted, System.StringComparison.OrdinalIgnoreCase) >= 0);
            return key == null ? null : Find(key, root) as TMP_FontAsset;
        }

        public static void LogTeeth(bool ok)
        {
            if (teethLogged) return;
            teethLogged = true;
            Plugin.Log.LogInfo("RefPaths: Teeth " + (ok ? "found" : "not found"));
        }

        static void Build()
        {
            if (built) return;
            built = true;
            foreach (var e in RefPathTable.Entries)
            {
                paths[e[1]] = e[2];
                if (e[0] == "font") fontNames.Add(e[1]);
            }
        }

        // One path step: F:field[i].field (field, list index), G (component to GameObject), T (GameObject to Transform),
        // I:i=name (child i of a Transform), K:Script#n (n-th component of that script on a GameObject).
        static object Step(object cur, string step)
        {
            if (cur is UnityEngine.Object uo && uo == null) return null;
            if (step == "G") return (cur as Component)?.gameObject;
            if (step == "T") return (cur as GameObject)?.transform;
            if (step.StartsWith("F:")) return Field(cur, step.Substring(2));
            if (step.StartsWith("I:"))
            {
                var t = cur as Transform;
                if (t == null) return null;
                var parts = step.Substring(2).Split(new[] { '=' }, 2);
                int i = int.Parse(parts[0]);
                if (i >= 0 && i < t.childCount)
                {
                    var c = t.GetChild(i);
                    if (parts.Length == 1 || c.name == parts[1]) return c;
                }
                return parts.Length == 2 ? t.Find(parts[1]) : null;
            }
            if (step.StartsWith("K:"))
            {
                var go = cur as GameObject;
                var sp = step.Substring(2).Split('#');
                var type = typeof(CL_GameManager).Assembly.GetType(sp[0]);
                int n = sp.Length > 1 ? int.Parse(sp[1]) : 0;
                if (go == null || type == null) return null;
                var comps = go.GetComponents(type);
                return n < comps.Length ? comps[n] : null;
            }
            return null;
        }

        static object Field(object obj, string path)
        {
            object cur = obj;
            foreach (var seg in path.Split('.'))
            {
                if (cur == null) return null;
                string name = seg;
                int index = -1;
                int b = seg.IndexOf('[');
                if (b >= 0)
                {
                    name = seg.Substring(0, b);
                    index = int.Parse(seg.Substring(b + 1).TrimEnd(']'));
                }
                cur = FieldValue(cur, name);
                if (index >= 0)
                {
                    var list = cur as IList;
                    cur = list != null && index < list.Count ? list[index] : null;
                }
            }
            return cur;
        }

        static object FieldValue(object obj, string name)
        {
            for (var t = obj.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(obj);
            }
            return null;
        }
    }
}
