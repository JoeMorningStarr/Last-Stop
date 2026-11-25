using System.Collections.Generic;
using UnityEngine;

// Hand edits on top of the generated levels.
// "Last Stop > Level Editing > Bake ..." builds a level inside the scene as an editable copy (a "LEVEL EDIT" object).
// Move, rotate, scale, delete or duplicate anything in it, or drop in new objects, and save the scene.
// When the game runs, the level is still built by code, then every change in the copy is applied to it:
// moved things move, deleted things are removed, new things are added. The copy itself is never used in play.
// Objects are matched by name, parent name and the position they were generated at, so edits survive
// most code updates; if something no longer matches it is simply left as the code made it.

public static class LevelEdits
{
    // Identity of every object under root, in a fixed order.
    public static Dictionary<string, Transform> Keys(Transform root)
    {
        var map = new Dictionary<string, Transform>();
        var stack = new Stack<Transform>();
        stack.Push(root);
        var order = new List<Transform>();
        while (stack.Count > 0)
        {
            var t = stack.Pop();
            order.Add(t);
            if (t != root && t.GetComponent<Animator>() != null) continue;   // a character: its bones are not edited one by one
            for (int i = t.childCount - 1; i >= 0; i--) stack.Push(t.GetChild(i));
        }
        foreach (var t in order)
        {
            if (t == root) continue;
            string baseKey = KeyOf(t);
            string k = baseKey; int n = 1;
            while (map.ContainsKey(k)) k = baseKey + "#" + (n++);
            map[k] = t;
        }
        return map;
    }

    static string KeyOf(Transform t)
    {
        Vector3 p = t.position;
        string parent = t.parent != null ? t.parent.name : "";
        return parent + "/" + t.name + "@" + Mathf.RoundToInt(p.x * 100f) + "," + Mathf.RoundToInt(p.y * 100f) + "," + Mathf.RoundToInt(p.z * 100f);
    }

    // Applies an editable copy to the level the code just built.
    public static void Apply(Transform runtimeRoot, EditRoot edit)
    {
        if (runtimeRoot == null || edit == null) return;
        var run = Keys(runtimeRoot);
        var back = new Dictionary<Transform, string>();
        foreach (var kv in run) back[kv.Value] = kv.Key;
        var used = new HashSet<string>();
        int moved = 0, added = 0, removed = 0;

        // walk the copy top-down
        var stack = new Stack<Transform>();
        for (int i = edit.transform.childCount - 1; i >= 0; i--) stack.Push(edit.transform.GetChild(i));
        while (stack.Count > 0)
        {
            var e = stack.Pop();
            var id = e.GetComponent<EditId>();
            Transform target;
            if (id != null && !used.Contains(id.key) && run.TryGetValue(id.key, out target) && target != null)
            {
                used.Add(id.key);
                var pid = e.parent != null ? e.parent.GetComponent<EditId>() : null;
                string runParentKey; back.TryGetValue(target.parent, out runParentKey);
                bool sameParent = (pid == null && target.parent == runtimeRoot) || (pid != null && pid.key == runParentKey);
                if (sameParent)
                {
                    if ((target.localPosition - e.localPosition).sqrMagnitude > 1e-6f || Quaternion.Angle(target.localRotation, e.localRotation) > 0.01f
                        || (target.localScale - e.localScale).sqrMagnitude > 1e-6f) moved++;
                    target.localPosition = e.localPosition; target.localRotation = e.localRotation; target.localScale = e.localScale;
                }
                else
                {
                    target.position = e.position; target.rotation = e.rotation; moved++;
                }
                if (target.gameObject.activeSelf != e.gameObject.activeSelf) target.gameObject.SetActive(e.gameObject.activeSelf);
                if (e.GetComponent<Animator>() == null)
                    for (int i = e.childCount - 1; i >= 0; i--) stack.Push(e.GetChild(i));
            }
            else
            {
                // something new (dropped in, or a duplicate): copy it into the level under the matching parent
                Transform parent = runtimeRoot;
                var pid = e.parent != null ? e.parent.GetComponent<EditId>() : null;
                Transform mapped;
                if (pid != null && run.TryGetValue(pid.key, out mapped) && mapped != null) parent = mapped;
                var copy = Object.Instantiate(e.gameObject, e.position, e.rotation, parent);
                copy.name = e.name;
                copy.transform.localScale = e.localScale;
                foreach (var x in copy.GetComponentsInChildren<EditId>(true)) Object.Destroy(x);
                copy.SetActive(e.gameObject.activeSelf);
                added++;
            }
        }

        // things deleted from the copy
        var present = new HashSet<string>();
        foreach (var id in edit.GetComponentsInChildren<EditId>(true)) present.Add(id.key);
        foreach (var k in edit.bakedKeys)
        {
            if (present.Contains(k)) continue;
            Transform t;
            if (run.TryGetValue(k, out t) && t != null) { Object.Destroy(t.gameObject); removed++; }
        }
        Debug.Log("[LastStop] Level edits applied (chapter " + edit.chapter + "): " + moved + " moved, " + added + " added, " + removed + " removed.");
    }

    public const string Prefix = "LEVEL EDIT";

    // Hides every editable copy in the scene (they are only for editing) and returns the usable ones.
    // Copies are also found by name, so a copy whose scripts are missing still never shows up in play.
    public static EditRoot[] HideAll()
    {
        var all = Object.FindObjectsOfType<EditRoot>(true);
        foreach (var r in all) r.gameObject.SetActive(false);
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        foreach (var go in scene.GetRootGameObjects())
            if (go.name.StartsWith("LEVEL PREVIEW")) go.SetActive(false);   // the editor-only picture of the level
        foreach (var go in scene.GetRootGameObjects())
            if (go.name.StartsWith(Prefix) && go.GetComponent<EditRoot>() == null)
            {
                go.SetActive(false);
                Debug.LogWarning("[LastStop] '" + go.name + "' is an old edit copy that cannot be read. Use Last Stop > Level Editing again to make a new one.");
                Object.Destroy(go);
            }
        return all;
    }
}
