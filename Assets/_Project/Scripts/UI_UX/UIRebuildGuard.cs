using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Unity can throw away a running UIDocument's visual tree and clone a fresh one (seen 2027-01-01, trigger unknown).
/// The scripts still hold the old elements: every button is dead and overlays that are hidden by code show again.
/// This keeps each document's first tree and, when Unity swaps in a new one, hangs the old one back inside it,
/// so cached references, callbacks and hidden states all keep working. It also writes down what was going on.
/// </summary>
[DefaultExecutionOrder(-32000)]   // before the scripts that re-add themselves when they find they are off screen
public sealed class UIRebuildGuard : MonoBehaviour
{
    private sealed class Doc
    {
        public UIDocument doc;
        public VisualElement kept, host;
        public VisualTreeAsset asset;
        public PanelSettings panel;
    }

    private readonly List<Doc> _docs = new();
    private readonly Queue<string> _recent = new();
    private readonly StringBuilder _swapped = new();
    private float _nextScan, _focusAt = -1f, _resizeAt = -1f;
    private int _width, _height;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var go = new GameObject("[UIRebuildGuard]") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        go.AddComponent<UIRebuildGuard>().Scan();
    }

    private void OnEnable()
    {
        _width = Screen.width; _height = Screen.height;
        Application.logMessageReceived += Remember;
    }

    private void OnDisable() => Application.logMessageReceived -= Remember;

    private void OnApplicationFocus(bool on) { if (on) _focusAt = Time.unscaledTime; }

    private void Remember(string message, string stack, LogType type)
    {
        if (message.StartsWith("[UIRebuildGuard]")) return;
        int cut = message.IndexOf('\n');
        if (cut >= 0) message = message.Substring(0, cut);
        _recent.Enqueue($"{Time.unscaledTime:F1}s {type}: {(message.Length > 160 ? message.Substring(0, 160) : message)}");
        while (_recent.Count > 12) _recent.Dequeue();
    }

    private void Update() => Check();
    private void LateUpdate() => Check();

    private void Check()
    {
        if (Screen.width != _width || Screen.height != _height) { _width = Screen.width; _height = Screen.height; _resizeAt = Time.unscaledTime; }
        if (Time.unscaledTime >= _nextScan) Scan();

        _swapped.Clear();
        for (int i = _docs.Count - 1; i >= 0; i--)
        {
            var d = _docs[i];
            // Switched off, or given another screen or panel: a script meant it, start over with whatever comes next.
            if (d.doc == null || !d.doc.isActiveAndEnabled || d.doc.visualTreeAsset != d.asset || d.doc.panelSettings != d.panel) { _docs.RemoveAt(i); continue; }
            var now = d.doc.rootVisualElement;
            if (now == null || now == d.host) continue;
            Restore(d, now);
            _swapped.Append(d.doc.name).Append(", ");
        }
        if (_swapped.Length > 0) Report();
    }

    private static void Restore(Doc d, VisualElement fresh)
    {
        // Anything a script added straight to the previous host belongs with the kept tree.
        if (d.host != d.kept)
            for (int i = d.host.childCount - 1; i >= 0; i--)
                if (d.host[i] != d.kept) d.kept.Add(d.host[i]);

        fresh.Clear();
        fresh.pickingMode = PickingMode.Ignore;
        d.kept.style.position = Position.Absolute;
        d.kept.style.left = 0f; d.kept.style.top = 0f; d.kept.style.right = 0f; d.kept.style.bottom = 0f;
        fresh.Add(d.kept);
        d.host = fresh;
    }

    private void Scan()
    {
        _nextScan = Time.unscaledTime + 0.5f;
        foreach (var doc in FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude))
        {
            var root = doc.rootVisualElement;
            if (root == null || !doc.isActiveAndEnabled || _docs.Exists(d => d.doc == doc)) continue;
            _docs.Add(new Doc { doc = doc, kept = root, host = root, asset = doc.visualTreeAsset, panel = doc.panelSettings });
        }
    }

    private void Report()
    {
        string since(float at) => at < 0f ? "never" : $"{Time.unscaledTime - at:F1}s ago";
        string extra = "";
#if UNITY_EDITOR
        extra = $", compiling={UnityEditor.EditorApplication.isCompiling}, importing={UnityEditor.EditorApplication.isUpdating}, " +
                $"editor selection={(UnityEditor.Selection.activeObject != null ? UnityEditor.Selection.activeObject.name : "none")}";
#endif
        Debug.LogWarning($"[UIRebuildGuard] Unity rebuilt the interface; the old one is back on screen. Documents: {_swapped}\n" +
                         $"time={Time.unscaledTime:F1}s, frame={Time.frameCount}, timeScale={Time.timeScale}, screen={Screen.width}x{Screen.height} " +
                         $"(resized {since(_resizeAt)}), focused={Application.isFocused} (regained {since(_focusAt)}){extra}\n" +
                         "Last log lines:\n" + string.Join("\n", _recent));
    }
}
