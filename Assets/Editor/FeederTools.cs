using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Feeder pipeline: 1) empty meshes, 2) prefab variants, 3) scene setup. Menu: ZooKeeper/Feeders/*
public static class FeederTools
{
    enum Kind { HAY, APPLES, WATER }

    class Def
    {
        public string model, emptyName, prefab, baseName;
        public Kind kind;
        public CollectableType type;
    }

    static readonly Def[] Defs =
    {
        new Def { model = "trough_hay",    emptyName = "trough_hay_empty",    prefab = "feeder_hay",         baseName = "trough_hay",    kind = Kind.HAY,    type = CollectableType.HYE },
        new Def { model = "trough_apples", emptyName = "trough_apples_empty", prefab = "feeder_apples",      baseName = "trough_apples", kind = Kind.APPLES, type = CollectableType.APPLE },
        new Def { model = "basin_small",   emptyName = "basin_small_empty",   prefab = "feeder_water",       baseName = "basin_small",   kind = Kind.WATER,  type = CollectableType.WATER },
        new Def { model = "basin",         emptyName = "basin_empty",         prefab = "feeder_water_big",   baseName = "basin",         kind = Kind.WATER,  type = CollectableType.WATER },
    };

    const string ModelsDir = "Assets/Zoo/Models/";
    const string GeneratedDir = "Assets/Zoo/Models/Generated";
    const string FeedingDir = "Assets/Zoo/Prefabs/Feeding/";
    const string PalettePath = "Assets/Zoo/Textures/palette.png";
    const string BlobPrefabPath = "Assets/Zoo/Prefabs/Props/blob.prefab";
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string SceneBackup = "C:/Users/alanf/AppData/Local/Temp/claude/s/291025014558/scratchpad/Main.before-feeders.unity";

    static readonly string[] Sections =
    {
        "Section_02_Giraffe", "Section_03_Lion", "Section_04_Elephant", "Section_05_Tiger", "Section_06_Panda"
    };

    [MenuItem("ZooKeeper/Feeders/Run All (meshes, prefabs, scene)")]
    static void RunAll()
    {
        if (!GenerateMeshes()) return;
        AssetDatabase.Refresh();
        CreatePrefabs();
        SetupScene();
    }

    [MenuItem("ZooKeeper/Feeders/Generate Empty Meshes")]
    static void GenerateMeshesMenu() { GenerateMeshes(); }

    [MenuItem("ZooKeeper/Feeders/Create Prefab Variants")]
    static void CreatePrefabsMenu() { CreatePrefabs(); }

    [MenuItem("ZooKeeper/Feeders/Setup Scene")]
    static void SetupSceneMenu() { SetupScene(); }

    // ------------------------------------------------------------------ meshes

    static bool GenerateMeshes()
    {
        var log = new StringBuilder("[Feeders] Generate empty meshes\n");
        var palette = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!palette.LoadImage(File.ReadAllBytes(PalettePath))) { Debug.LogError("[Feeders] cannot read palette"); return false; }

        Directory.CreateDirectory(GeneratedDir);
        AssetDatabase.Refresh();

        foreach (var d in Defs)
        {
            string path = ModelsDir + d.model + ".fbx";
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) { Debug.LogError("[Feeders] missing model " + path); return false; }

            bool wasReadable = imp.isReadable;
            if (!wasReadable) { imp.isReadable = true; imp.SaveAndReimport(); }
            try
            {
                var src = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
                if (src == null) { Debug.LogError("[Feeders] no mesh in " + path); return false; }

                var clone = BuildEmpty(src, d, palette, log);
                clone.name = d.emptyName;
                string outPath = GeneratedDir + "/" + d.emptyName + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(outPath);
                if (existing != null) { EditorUtility.CopySerialized(clone, existing); Object.DestroyImmediate(clone); EditorUtility.SetDirty(existing); }
                else AssetDatabase.CreateAsset(clone, outPath);
            }
            finally
            {
                if (!wasReadable) { imp.isReadable = false; imp.SaveAndReimport(); }
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log(log.ToString());
        return true;
    }

    static bool IsContent(Kind kind, Color c)
    {
        float r = c.r * 255f, g = c.g * 255f, b = c.b * 255f;
        switch (kind)
        {
            case Kind.HAY: return r >= 150f && g >= 0.75f * r;                       // yellow, wood is g/r <= 0.68
            case Kind.WATER: return b >= 200f && b - r >= 80f;                         // blue
            default: // APPLES: red fruit, plus the dark stems/bed (b <= 40, wood has b >= 43)
                return (r >= 150f && g <= 0.3f * r) || (r <= 150f && b <= 40f);
        }
    }

    static Mesh BuildEmpty(Mesh src, Def d, Texture2D pal, StringBuilder log)
    {
        var m = Object.Instantiate(src);
        var verts = m.vertices;
        var normals = m.normals;
        var uvs = m.uv;
        var cols = m.colors32;
        var tris = m.triangles;
        int vc = verts.Length, tc = tris.Length / 3;
        bool hasCol = cols != null && cols.Length == vc;
        bool hasNormals = normals != null && normals.Length == vc;

        var vertColor = new Color[vc];
        for (int i = 0; i < vc; i++)
        {
            var uv = uvs[i];
            int px = Mathf.Clamp((int)(uv.x * pal.width), 0, pal.width - 1);
            int py = Mathf.Clamp((int)(uv.y * pal.height), 0, pal.height - 1);
            Color c = pal.GetPixel(px, py);
            if (hasCol) c *= (Color)cols[i];
            vertColor[i] = c;
        }

        var content = new bool[tc];
        int nContent = 0;
        for (int t = 0; t < tc; t++)
        {
            Color avg = (vertColor[tris[t * 3]] + vertColor[tris[t * 3 + 1]] + vertColor[tris[t * 3 + 2]]) / 3f;
            if (IsContent(d.kind, avg)) { content[t] = true; nContent++; }
        }

        bool fallback = false;
        if (nContent == 0)
        {
            // Unclear classification: darken the top-most triangles instead.
            fallback = true;
            float maxY = verts.Max(v => v.y);
            float minY = verts.Min(v => v.y);
            float limit = minY + 0.7f * (maxY - minY);
            for (int t = 0; t < tc; t++)
            {
                float lo = Mathf.Min(verts[tris[t * 3]].y, verts[tris[t * 3 + 1]].y, verts[tris[t * 3 + 2]].y);
                if (lo >= limit) { content[t] = true; nContent++; }
            }
        }

        // A vertex is rewritten only if every triangle using it is content.
        var used = new int[vc];
        var usedByOther = new bool[vc];
        for (int t = 0; t < tc; t++)
            for (int k = 0; k < 3; k++)
            {
                int vi = tris[t * 3 + k];
                if (content[t]) used[vi]++; else usedByOther[vi] = true;
            }
        int mixed = 0;
        var isContentVert = new bool[vc];
        for (int i = 0; i < vc; i++)
        {
            if (used[i] > 0 && usedByOther[i]) mixed++;
            isContentVert[i] = used[i] > 0 && !usedByOther[i];
        }

        float floorY = float.MaxValue;
        for (int i = 0; i < vc; i++) if (isContentVert[i]) floorY = Mathf.Min(floorY, verts[i].y);
        if (floorY == float.MaxValue) floorY = 0f;

        // Container interior colour: most common (quantized) colour of non-content triangles at or above the floor.
        var groups = new Dictionary<int, List<int>>();
        for (int t = 0; t < tc; t++)
        {
            if (content[t]) continue;
            float hi = Mathf.Max(verts[tris[t * 3]].y, verts[tris[t * 3 + 1]].y, verts[tris[t * 3 + 2]].y);
            if (hi < floorY - 1e-4f) continue;
            int rep = tris[t * 3];
            Color c = vertColor[rep];
            int key = ((int)(c.r * 64f) << 16) | ((int)(c.g * 64f) << 8) | (int)(c.b * 64f);
            List<int> l;
            if (!groups.TryGetValue(key, out l)) groups[key] = l = new List<int>();
            l.Add(rep);
        }
        int repVert = groups.Count > 0 ? groups.OrderByDescending(g => g.Value.Count).First().Value[0] : -1;

        if (repVert >= 0)
        {
            Vector2 repUv = uvs[repVert];
            Color32 repCol = hasCol ? cols[repVert] : (Color32)Color.white;
            var dark = new Color32((byte)(repCol.r * 0.55f), (byte)(repCol.g * 0.55f), (byte)(repCol.b * 0.55f), repCol.a);
            for (int i = 0; i < vc; i++)
            {
                if (!isContentVert[i]) continue;
                var v = verts[i]; v.y = Mathf.Min(v.y, floorY); verts[i] = v;
                uvs[i] = repUv;
                if (hasCol) cols[i] = dark;
                if (hasNormals) normals[i] = Vector3.up;
            }
        }

        m.vertices = verts;
        if (hasNormals) m.normals = normals;
        m.uv = uvs;
        if (hasCol) m.colors32 = cols;
        m.RecalculateBounds();

        log.AppendLine(string.Format("  {0}: tris {1}, content tris {2}{3}, verts {4}->{5}, mixed verts left untouched {6}, floorY {7:F3}, interior colour {8}",
            d.model, tc, nContent, fallback ? " (FALLBACK: no distinct cluster, darkened top triangles)" : "", vc, m.vertexCount, mixed, floorY,
            repVert >= 0 ? "found" : "NOT FOUND (nothing recoloured)"));
        return m;
    }

    // ------------------------------------------------------------------ prefabs

    static void CreatePrefabs()
    {
        Directory.CreateDirectory(FeedingDir);
        foreach (var d in Defs)
        {
            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FeedingDir + d.baseName + ".prefab");
            var empty = AssetDatabase.LoadAssetAtPath<Mesh>(GeneratedDir + "/" + d.emptyName + ".asset");
            if (basePrefab == null || empty == null) { Debug.LogError("[Feeders] missing base prefab or empty mesh for " + d.baseName); continue; }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            inst.name = d.prefab;
            var mf = inst.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.GetComponent<MeshRenderer>() == null)
            {
                Debug.LogError("[Feeders] " + d.baseName + " has no MeshFilter+MeshRenderer, skipped");
                Object.DestroyImmediate(inst);
                continue;
            }

            var full = mf.sharedMesh;
            var fc = mf.GetComponent<FeedingContainer>();
            if (fc == null) fc = mf.gameObject.AddComponent<FeedingContainer>();
            var so = new SerializedObject(fc);
            so.FindProperty("_resourceType").enumValueIndex = (int)d.type;
            so.FindProperty("_costPerClick").intValue = 1;
            so.FindProperty("_meshFilter").objectReferenceValue = mf;
            so.FindProperty("_fullMesh").objectReferenceValue = full;
            so.FindProperty("_emptyMesh").objectReferenceValue = empty;
            so.FindProperty("_initialState").enumValueIndex = (int)ContainerState.EMPTY;
            var rp = so.FindProperty("_renderer");
            if (rp != null) rp.objectReferenceValue = mf.GetComponent<MeshRenderer>();
            so.ApplyModifiedPropertiesWithoutUndo();

            mf.sharedMesh = empty; // starts EMPTY, also in the editor

            PrefabUtility.SaveAsPrefabAsset(inst, FeedingDir + d.prefab + ".prefab");
            Object.DestroyImmediate(inst);
            Debug.Log("[Feeders] prefab " + d.prefab + " created (variant of " + d.baseName + ")");
        }
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ scene

    static string SrcName(GameObject go)
    {
        var s = PrefabUtility.GetCorrespondingObjectFromSource(go);
        return s != null ? s.name : null;
    }

    static Def DefForBase(string baseName) { return Defs.FirstOrDefault(d => d.baseName == baseName); }

    static GameObject LoadFeeder(Def d) { return AssetDatabase.LoadAssetAtPath<GameObject>(FeedingDir + d.prefab + ".prefab"); }

    static void SetupScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.isLoaded || scene.path != ScenePath) { Debug.LogError("[Feeders] Main scene is not the active loaded scene. Aborted."); return; }
        if (scene.isDirty) { Debug.LogError("[Feeders] Scene has unsaved changes. Save or discard them, then run again. Aborted."); return; }

        var map = GameObject.Find("Map");
        if (map == null) { Debug.LogError("[Feeders] Map not found. Aborted."); return; }
        foreach (var d in Defs) if (LoadFeeder(d) == null) { Debug.LogError("[Feeders] prefab " + d.prefab + " missing, run Create Prefab Variants first. Aborted."); return; }
        var blobPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BlobPrefabPath);

        try { Directory.CreateDirectory(Path.GetDirectoryName(SceneBackup)); File.Copy(ScenePath, SceneBackup, true); }
        catch (System.Exception e) { Debug.LogWarning("[Feeders] backup copy failed: " + e.Message); }

        var log = new StringBuilder("[Feeders] Setup scene\n");

        var before = new Dictionary<int, Matrix4x4>();
        foreach (var r in map.GetComponentsInChildren<Renderer>(true)) before[r.GetInstanceID()] = r.transform.localToWorldMatrix;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup feeders");
        int group = Undo.GetCurrentGroup();

        foreach (var secName in Sections)
        {
            var sec = map.transform.Find(secName);
            var feeding = sec != null ? sec.Find("Feeding") : null;
            if (feeding == null) { log.AppendLine(secName + ": Feeding NOT FOUND"); continue; }

            // 1) replace existing containers
            foreach (var child in feeding.Cast<Transform>().ToList())
            {
                if (child.GetComponentInChildren<FeedingContainer>(true) != null) continue;
                string sn = SrcName(child.gameObject);
                var def = sn != null ? DefForBase(sn) : null;
                if (def == null) continue;
                string oldName = child.name;
                var n = Replace(child, def, log);
                log.AppendLine(string.Format("  {0}: {1} -> {2} at {3}", secName, oldName, def.prefab, n.transform.position.ToString("F3")));
            }

            // 2) add missing trough
            foreach (var wanted in new[] { CollectableType.HYE, CollectableType.APPLE })
            {
                var have = feeding.GetComponentsInChildren<FeedingContainer>(true);
                if (have.Any(f => f.ResourceType == wanted)) continue;
                var other = have.FirstOrDefault(f => f.ResourceType == (wanted == CollectableType.HYE ? CollectableType.APPLE : CollectableType.HYE));
                if (other == null) { log.AppendLine("  " + secName + ": no reference trough, cannot place " + wanted); continue; }
                AddTrough(sec, feeding, other, Defs.First(d => d.type == wanted && d.kind != Kind.WATER), blobPrefab, log);
            }
        }

        Undo.CollapseUndoOperations(group);

        // verification
        int bad = 0, checkedCount = 0;
        foreach (var kv in before)
        {
            var r = EditorUtility.InstanceIDToObject(kv.Key) as Renderer;
            if (r == null) continue;
            checkedCount++;
            var a = kv.Value; var b = r.transform.localToWorldMatrix;
            for (int i = 0; i < 16; i++) if (Mathf.Abs(a[i] - b[i]) > 1e-4f) { bad++; log.AppendLine("  MOVED: " + r.name); break; }
        }
        log.AppendLine(string.Format("Renderers snapshot: {0} still present, {1} with changed world matrix (replaced feeders are new objects)", checkedCount, bad));

        foreach (var secName in Sections)
        {
            var sec = map.transform.Find(secName);
            if (sec == null) continue;
            var cs = sec.GetComponentsInChildren<FeedingContainer>(true);
            log.AppendLine(secName + ": " + cs.Length + " containers");
            foreach (var c in cs)
            {
                bool blob = c.transform.Cast<Transform>().Any(t => SrcName(t.gameObject) == "blob");
                log.AppendLine(string.Format("    {0} {1} state={2} blob={3} pos={4}", c.name, c.ResourceType, c.State, blob, c.transform.position.ToString("F3")));
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log(log.ToString());
    }

    static GameObject Replace(Transform old, Def def, StringBuilder log)
    {
        var parent = old.parent;
        var n = (GameObject)PrefabUtility.InstantiatePrefab(LoadFeeder(def), parent);
        Undo.RegisterCreatedObjectUndo(n, "Create feeder");
        n.name = old.name;
        n.transform.SetSiblingIndex(old.GetSiblingIndex());
        n.transform.SetPositionAndRotation(old.position, old.rotation);
        n.transform.localScale = old.localScale;
        foreach (var c in old.Cast<Transform>().ToList())
        {
            try { Undo.SetTransformParent(c, n.transform, "Move child"); }
            catch (System.Exception e) { log.AppendLine("  could not move child " + c.name + ": " + e.Message); }
        }
        Undo.DestroyObjectImmediate(old.gameObject);
        return n;
    }

    static bool OverlapXZ(Bounds a, Bounds b, float pad)
    {
        return a.min.x < b.max.x + pad && a.max.x > b.min.x - pad && a.min.z < b.max.z + pad && a.max.z > b.min.z - pad;
    }

    static void AddTrough(Transform sec, Transform feeding, FeedingContainer reference, Def def, GameObject blobPrefab, StringBuilder log)
    {
        var refT = reference.transform;
        var n = (GameObject)PrefabUtility.InstantiatePrefab(LoadFeeder(def), feeding);
        Undo.RegisterCreatedObjectUndo(n, "Create feeder");
        n.name = def.baseName;
        n.transform.SetPositionAndRotation(refT.position, refT.rotation);
        n.transform.localScale = refT.localScale;

        var nr = n.GetComponentInChildren<Renderer>();
        Bounds nb = nr.bounds;

        // obstacles: every renderer in the section except shadows, ground tiles and tiny flowers/grass
        var obstacles = new List<Bounds>();
        var fences = new List<Bounds>();
        var tiles = new List<Bounds>();
        foreach (var r in sec.GetComponentsInChildren<Renderer>(false))
        {
            if (r.transform.IsChildOf(n.transform)) continue;
            string sn = SrcName(r.gameObject);
            if (sn == "blob") continue;
            Transform grp = r.transform;
            while (grp.parent != null && grp.parent != sec) grp = grp.parent;
            if (grp.name == "Tiles") { tiles.Add(r.bounds); continue; }
            if (grp.name == "Flowers") continue;
            if (grp.name == "Fences") fences.Add(r.bounds);
            obstacles.Add(r.bounds);
        }

        bool hasFence = fences.Count > 0;
        Bounds fence = hasFence ? fences[0] : new Bounds();
        foreach (var f in fences) fence.Encapsulate(f);

        var cands = new List<Vector3>();
        float[] gaps = { 0.3f, 0.6f, 1.0f, 1.6f };
        float sx = nb.size.x, sz = nb.size.z;
        Vector3 toCentre = hasFence ? fence.center - nb.center : Vector3.zero;
        float sgn = toCentre.x >= 0f ? 1f : -1f;
        foreach (float g in gaps) { cands.Add(new Vector3(sgn * (sx + g), 0, 0)); cands.Add(new Vector3(-sgn * (sx + g), 0, 0)); }
        float sgz = toCentre.z >= 0f ? 1f : -1f;
        foreach (float g in gaps) { cands.Add(new Vector3(0, 0, sgz * (sz + g))); cands.Add(new Vector3(0, 0, -sgz * (sz + g))); }

        Vector3? chosen = null;
        foreach (var delta in cands)
        {
            var cb = new Bounds(nb.center + delta, nb.size);
            if (hasFence && (cb.min.x < fence.min.x || cb.max.x > fence.max.x || cb.min.z < fence.min.z || cb.max.z > fence.max.z)) continue;
            if (tiles.Count > 0 && !tiles.Any(t => cb.center.x >= t.min.x && cb.center.x <= t.max.x && cb.center.z >= t.min.z && cb.center.z <= t.max.z)) continue;
            if (obstacles.Any(o => OverlapXZ(cb, o, 0.05f))) continue;
            chosen = delta; break;
        }

        if (!chosen.HasValue)
        {
            Undo.DestroyObjectImmediate(n);
            log.AppendLine("  " + sec.name + ": NO FREE SPOT found for " + def.prefab + " (not added)");
            return;
        }

        n.transform.position = refT.position + chosen.Value;

        // blob: same local offset/scale/rotation as the reference's blob (same trough rule), else the rule formula
        Transform refBlob = refT.Cast<Transform>().FirstOrDefault(t => SrcName(t.gameObject) == "blob");
        var blob = (GameObject)PrefabUtility.InstantiatePrefab(blobPrefab, n.transform);
        Undo.RegisterCreatedObjectUndo(blob, "Create blob");
        if (refBlob != null)
        {
            blob.transform.localPosition = refBlob.localPosition;
            blob.transform.localRotation = refBlob.localRotation;
            blob.transform.localScale = refBlob.localScale;
            blob.name = refBlob.name;
        }
        else
        {
            float s = n.transform.lossyScale.x;
            blob.transform.position = new Vector3(n.transform.position.x + 0.48f * s, 0.055f, n.transform.position.z + 0.18f * s);
            blob.transform.localScale = Vector3.one; // rule scale (3.0, 1.8) * s applied via world scale below
            var p = blob.transform.parent; blob.transform.SetParent(null, true);
            blob.transform.localScale = new Vector3(3.0f * s, blob.transform.localScale.y, 1.8f * s);
            blob.transform.SetParent(p, true);
            log.AppendLine("  (no reference blob, used rule formula; check its rotation/scale)");
        }

        log.AppendLine(string.Format("  {0}: added {1} at {2} (offset {3}), free of overlaps", sec.name, def.prefab, n.transform.position.ToString("F3"), chosen.Value.ToString("F2")));
    }
}
