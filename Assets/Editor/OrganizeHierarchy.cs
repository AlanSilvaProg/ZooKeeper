using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Reorganizes the flat children of each Map group into subgroups and parents blob shadows to their casters.
public static class OrganizeHierarchy
{
    const string MapName = "Map";
    const string ShadowsName = "Shadows";

    static readonly string[] Groups =
    {
        "Background", "Path", "Section_01_Resources", "Section_02_Giraffe",
        "Section_03_Lion", "Section_04_Elephant", "Section_05_Tiger", "Section_06_Panda"
    };

    // type -> (kx, kz, rx, rz)
    static readonly Dictionary<string, float[]> Rules = new Dictionary<string, float[]>
    {
        {"tree_round", new[]{1.04f,0.55f,6.5f,5.5f}},
        {"tree_round_b", new[]{1.04f,0.55f,6.5f,5.5f}},
        {"tree_apple", new[]{1.04f,0.55f,6.5f,5.5f}},
        {"bush_round", new[]{0.384f,0.192f,2.4f,1.92f}},
        {"bush_long", new[]{0.768f,0.2f,4.8f,2.04f}},
        {"hay_bale", new[]{0.326f,0.144f,2.04f,1.44f}},
        {"rock_c", new[]{0.25f,0.156f,1.56f,1.56f}},
        {"basin_small", new[]{0.442f,0.252f,2.76f,2.52f}},
        {"trough_apples", new[]{0.48f,0.18f,3.0f,1.8f}},
        {"trough_hay", new[]{0.48f,0.18f,3.0f,1.8f}},
        // Learned from pairs found in the scene (offset/scale ratios per caster scale)
        {"bucket", new[]{0.173f,0.108f,1.08f,1.08f}},
        {"barrel", new[]{0.288f,0.168f,1.8f,1.68f}},
        {"crate", new[]{0.326f,0.18f,2.04f,1.8f}},
        {"crate_apples", new[]{0.346f,0.192f,2.16f,1.92f}},
        {"basin", new[]{0.691f,0.384f,4.32f,3.84f}},
        {"sidebar_sign", new[]{0.614f,0.168f,3.84f,1.68f}},
        {"stump", new[]{0.288f,0.18f,1.8f,1.8f}},
        {"logs", new[]{0.346f,0.312f,2.16f,3.12f}},
        {"rock_a", new[]{0.538f,0.408f,3.36f,4.08f}},
        {"rock_b", new[]{0.499f,0.3f,3.12f,3.0f}},
        {"animal_giraffe", new[]{1.03f,0.532f,6.44f,5.32f}},
        {"animal_lion", new[]{1.075f,0.56f,6.72f,5.6f}},
        {"animal_elephant", new[]{1.12f,0.588f,7.0f,5.88f}},
    };

    static readonly string[] SubgroupOrder = { "Tiles", "Fences", "Trees", "Bushes", "Flowers", "Rocks", "Feeding", "Props", "Animal", "Sky", "Other" };

    static bool IsForbidden(string t)
    {
        return t.StartsWith("tile_") || t.StartsWith("fence_") || t.StartsWith("flower_") || t == "grass_tuft"
            || t == "cloud" || t == "hill" || t == "sky" || t == "blob" || t == "mushroom";
    }

    static string SubgroupFor(string t)
    {
        if (t.StartsWith("tile_")) return "Tiles";
        if (t == "fence_seg" || t == "fence_post" || t == "gate") return "Fences";
        if (t.StartsWith("tree_")) return "Trees";
        if (t.StartsWith("bush_")) return "Bushes";
        if (t.StartsWith("flower_") || t == "grass_tuft" || t == "mushroom") return "Flowers";
        if (t.StartsWith("rock_") || t == "logs" || t == "stump") return "Rocks";
        if (t.StartsWith("trough_") || t.StartsWith("basin") || t.StartsWith("hay_") || t == "crate_apples" || t == "bamboo" || t == "bucket" || t == "apple") return "Feeding";
        if (t == "barrel" || t == "crate" || t == "sidebar_sign" || t.StartsWith("signpost_") || t == "well") return "Props";
        if (t.StartsWith("animal_")) return "Animal";
        if (t == "sky" || t == "cloud" || t == "hill") return "Sky";
        return "Other";
    }

    static string SrcName(GameObject go)
    {
        var s = PrefabUtility.GetCorrespondingObjectFromSource(go);
        return s != null ? s.name : null;
    }

    [MenuItem("ZooKeeper/Organizar Hierarquia (dry run)")]
    static void DryRun() { Run(true); }

    [MenuItem("ZooKeeper/Organizar Hierarquia")]
    static void Apply() { Run(false); }

    class Pair { public Transform blob, caster; public float err; public string note; }

    static void Run(bool dry)
    {
        var mapGo = GameObject.Find(MapName);
        if (mapGo == null) { Debug.LogError("[Organize] Map not found"); return; }
        var log = new StringBuilder();
        log.AppendLine("[Organize] " + (dry ? "DRY RUN" : "APPLY"));

        if (!dry)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Organizar Hierarquia");
        }
        int undoGroup = Undo.GetCurrentGroup();

        foreach (var gname in Groups)
        {
            var gt = mapGo.transform.Find(gname);
            if (gt == null) { log.AppendLine(gname + ": NOT FOUND"); continue; }
            log.AppendLine("== " + gname);

            // Collect candidates: direct children and children of existing subgroups.
            var blobs = new List<Transform>();
            var casters = new List<Transform>();
            Transform shadows = gt.Find(ShadowsName);
            foreach (Transform c in gt)
            {
                string sn = SrcName(c.gameObject);
                if (sn == null)
                {
                    if (SubgroupOrder.Contains(c.name) || c.name == ShadowsName)
                    {
                        foreach (Transform cc in c)
                        {
                            string s2 = SrcName(cc.gameObject);
                            if (s2 == "blob") { if (c.name == ShadowsName) blobs.Add(cc); }
                            else if (s2 != null) casters.Add(cc);
                        }
                    }
                    continue;
                }
                if (sn == "blob") blobs.Add(c); else casters.Add(c);
            }

            var cand = casters.Where(c => !IsForbidden(SrcName(c.gameObject)) && !HasBlobChild(c)).ToList();
            var pairs = new List<Pair>();
            var usedCasters = new Dictionary<Transform, int>();
            var remaining = new List<Transform>(blobs);

            // Gate special case (Background)
            var gate = casters.FirstOrDefault(c => SrcName(c.gameObject) == "gate");
            if (gate != null)
            {
                Vector2[] gp = { new Vector2(1.08f, 15.5f), new Vector2(9.48f, 15.5f), new Vector2(6.08f, 15.22f) };
                foreach (var gpos in gp)
                {
                    Transform best = null; float bd = 0.6f;
                    foreach (var b in remaining)
                    {
                        float d = Vector2.Distance(new Vector2(b.position.x, b.position.z), gpos);
                        if (d < bd) { bd = d; best = b; }
                    }
                    if (best != null) { pairs.Add(new Pair { blob = best, caster = gate, err = bd, note = "gate" }); remaining.Remove(best); }
                }
            }

            // Stage 1: rule-based, greedy lowest score
            var scored = new List<Pair>();
            foreach (var b in remaining)
                foreach (var c in cand)
                {
                    float[] r;
                    if (!Rules.TryGetValue(SrcName(c.gameObject), out r)) continue;
                    float s = c.lossyScale.x;
                    var pp = new Vector2(c.position.x + r[0] * s, c.position.z + r[1] * s);
                    float dxz = Vector2.Distance(pp, new Vector2(b.position.x, b.position.z));
                    float ds = Mathf.Abs(b.lossyScale.x - r[2] * s) + Mathf.Abs(b.lossyScale.z - r[3] * s);
                    scored.Add(new Pair { blob = b, caster = c, err = dxz + ds, note = "rule dxz=" + dxz.ToString("F3") + " ds=" + ds.ToString("F3") });
                }
            foreach (var p in scored.OrderBy(p => p.err))
            {
                if (!remaining.Contains(p.blob) || usedCasters.ContainsKey(p.caster)) continue;
                float half = Mathf.Max(p.blob.lossyScale.x, p.blob.lossyScale.z) * 0.5f;
                if (p.err > 0.25f * half) continue; // tight: otherwise leave for stage 2
                pairs.Add(p); usedCasters[p.caster] = 1; remaining.Remove(p.blob);
            }

            // Stage 2: nearest pivot among casters (any non-forbidden type), one blob each
            var scored2 = new List<Pair>();
            foreach (var b in remaining)
                foreach (var c in cand)
                {
                    float d = Vector2.Distance(new Vector2(c.position.x, c.position.z), new Vector2(b.position.x, b.position.z));
                    scored2.Add(new Pair { blob = b, caster = c, err = d });
                }
            foreach (var p in scored2.OrderBy(p => p.err))
            {
                if (!remaining.Contains(p.blob) || usedCasters.ContainsKey(p.caster)) continue;
                float half = Mathf.Max(p.blob.lossyScale.x, p.blob.lossyScale.z) * 0.5f;
                p.note = "nearest k=(" + ((p.blob.position.x - p.caster.position.x) / p.caster.lossyScale.x).ToString("F3") + "," +
                         ((p.blob.position.z - p.caster.position.z) / p.caster.lossyScale.x).ToString("F3") + ") r=(" +
                         (p.blob.lossyScale.x / p.caster.lossyScale.x).ToString("F3") + "," + (p.blob.lossyScale.z / p.caster.lossyScale.x).ToString("F3") + ")";
                if (p.err > half) continue;
                pairs.Add(p); usedCasters[p.caster] = 1; remaining.Remove(p.blob);
            }

            log.AppendLine("  pairs by caster type: " + string.Join(", ", pairs.GroupBy(p => SrcName(p.caster.gameObject)).Select(g => g.Key + "=" + g.Count()).ToArray())
                + "; max err=" + (pairs.Count > 0 ? pairs.Max(p => p.err) : 0f).ToString("F4") + "; casters with >1 blob: "
                + string.Join(",", pairs.GroupBy(p => p.caster).Where(g => g.Count() > 1).Select(g => SrcName(g.Key.gameObject) + "x" + g.Count()).ToArray()));
            foreach (var p in pairs.Where(p => p.err > 0.02f || p.note == "gate"))
                log.AppendLine(string.Format("  PAIR blob '{0}' ({1:F2},{2:F2}) sc {3:F2}x{4:F2} -> {5} '{6}' ({7:F2},{8:F2}) sc {9:F2} err={10:F3} [{11}]",
                    p.blob.name, p.blob.position.x, p.blob.position.z, p.blob.lossyScale.x, p.blob.lossyScale.z,
                    SrcName(p.caster.gameObject), p.caster.name, p.caster.position.x, p.caster.position.z, p.caster.lossyScale.x, p.err, p.note));
            foreach (var b in remaining)
                log.AppendLine(string.Format("  UNMATCHED blob '{0}' ({1:F2},{2:F2}) sc {3:F2}x{4:F2} -> Shadows", b.name, b.position.x, b.position.z, b.lossyScale.x, b.lossyScale.z));

            if (dry) continue;

            foreach (var p in pairs)
                Undo.SetTransformParent(p.blob, p.caster, true, "Blob to caster");

            // Subgroups
            var subs = new Dictionary<string, Transform>();
            Transform GetSub(string n)
            {
                Transform t;
                if (subs.TryGetValue(n, out t)) return t;
                t = gt.Find(n);
                if (t == null)
                {
                    var go = new GameObject(n);
                    Undo.RegisterCreatedObjectUndo(go, "Create subgroup");
                    Undo.SetTransformParent(go.transform, gt, false, "Create subgroup");
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.identity;
                    go.transform.localScale = Vector3.one;
                }
                t = gt.Find(n);
                subs[n] = t;
                return t;
            }

            var direct = new List<Transform>();
            foreach (Transform c in gt) direct.Add(c);
            var counts = new SortedDictionary<string, int>();
            foreach (var c in direct)
            {
                string sn = SrcName(c.gameObject);
                if (sn == null && (SubgroupOrder.Contains(c.name) || c.name == ShadowsName)) continue; // existing subgroup
                string target;
                if (sn == "blob") target = ShadowsName;
                else if (sn == null) { target = "Other"; log.AppendLine("  OTHER (no prefab source): " + c.name); }
                else
                {
                    target = SubgroupFor(sn);
                    if (target == "Other") log.AppendLine("  OTHER (unmatched type): " + c.name + " [" + sn + "]");
                }
                Undo.SetTransformParent(c, GetSub(target), true, "Move to subgroup");
                int v; counts.TryGetValue(target, out v); counts[target] = v + 1;
            }
            log.AppendLine("  moved: " + string.Join(", ", counts.Select(kv => kv.Key + "=" + kv.Value).ToArray()));
        }

        if (!dry)
        {
            Undo.CollapseUndoOperations(undoGroup);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(mapGo.scene);
        }
        Debug.Log(log.ToString());
    }

    static bool HasBlobChild(Transform c)
    {
        foreach (Transform k in c) if (SrcName(k.gameObject) == "blob") return true;
        return false;
    }
}
