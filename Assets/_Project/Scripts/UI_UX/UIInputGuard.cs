using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using System.Collections.Generic;

public static class UIInputGuard
{
    private static List<UIDocument> _cachedDocs = new List<UIDocument>();
    private static float _lastRefresh;

    /// <summary>The UI element that most recently made IsPointerOverUIToolkit return true (read it via execute_code when a world click "does nothing").</summary>
    public static string LastBlocker;

    // TEMP-PROFILE (2026-10-23)
    private static readonly Unity.Profiling.ProfilerMarker _mUigRefresh = new("UIG.RefreshDocs");
    private static readonly Unity.Profiling.ProfilerMarker _mUigOver = new("UIG.IsPointerOverUIToolkit");

    private static void RefreshDocs()
    {
        if (Time.realtimeSinceStartup - _lastRefresh < 2.0f && _cachedDocs.Count > 0) return;

        using (_mUigRefresh.Auto())
            _cachedDocs = new List<UIDocument>(Object.FindObjectsByType<UIDocument>());
        _lastRefresh = Time.realtimeSinceStartup;
    }

    /// <summary>
    /// Returns true if the mouse pointer is currently over any pickable
    /// UI Toolkit element across all active UIDocuments.
    /// Handles what EventSystem.IsPointerOverGameObject() misses for UI Toolkit.
    /// </summary>
    public static bool IsPointerOverUIToolkit()
    {
        using (_mUigOver.Auto()) return IsPointerOverUIToolkitImpl();
    }

    private static bool IsPointerOverUIToolkitImpl()
    {
        // The pause menu / settings / save-load are world-blocking modals: the whole screen counts as UI while one is up (and briefly after it
        // closes), whatever panel.Pick happens to return. Everything that asks this question (hover, clicks, the camera, employee and machine
        // clicks) therefore stands down without each having to know about menus.
        if (UIModalGuard.IsBlockingWorld) { LastBlocker = "UIModalGuard (world-blocking modal)"; return true; }

        // The bottom bar, the side dock and floating HUD cards: BuildMenuUI tests their rects every frame.
        if (BuildMenuUI.Instance != null && BuildMenuUI.Instance.IsPointerOverBuildMenu) { LastBlocker = "BuildMenuUI (HUD bars and widgets)"; return true; }

        if (Mouse.current == null) return false;
        RefreshDocs();
        // Input System screen space has y UP from the bottom; ScreenToPanel wants y DOWN from the top (same flip as BuildMenuUI.TryScreenToPanel).
        // Unflipped, every UI element blocked the world in a band MIRRORED top-to-bottom: a pallet card in the upper half froze the camera
        // in an empty patch of floor below it, while the card itself let clicks through (Tad, 2026-11-27).
        var raw = Mouse.current.position.ReadValue();
        var screenPos = new Vector2(raw.x, Screen.height - raw.y);
        foreach (var doc in _cachedDocs)
        {
            if (doc == null || doc.rootVisualElement?.panel == null) continue;
            var panelPos = RuntimePanelUtils.ScreenToPanel(doc.rootVisualElement.panel, screenPos);
            var picked = doc.rootVisualElement.panel.Pick(panelPos);
            // Skip root, Ignore-mode elements, and TemplateContainer wrappers
            if (picked == null) continue;
            if (picked == doc.rootVisualElement) continue;
            if (picked.pickingMode == PickingMode.Ignore) continue;
            if (picked.GetType().Name.Contains("TemplateContainer")) continue;
            LastBlocker = $"{doc.name}/{picked.name}({picked.GetType().Name})";   // diagnostics: what swallowed a world click
            return true;
        }
        return false;
    }

    /// <summary>Raises <paramref name="e"/> above everything in its document: BringToFront at every level up the tree, because z-order inside one
    /// UIDocument is sibling order and a card added later (the order-pallet cards, hover popups) otherwise draws over it.</summary>
    public static void RaiseToFront(VisualElement e)
    {
        while (e != null && e.parent != null)
        {
            e.BringToFront();
            e = e.parent;
        }
    }

    /// <summary>
    /// Returns true if any UI Toolkit TextField currently has
    /// keyboard focus.
    /// </summary>
    public static bool IsTextFieldFocused
    {
        get
        {
            RefreshDocs();

            foreach (var doc in _cachedDocs)
            {
                if (doc == null || doc.rootVisualElement == null) continue;
                var focused = doc.rootVisualElement.focusController?.focusedElement;
                if (focused is TextField)
                    return true;
                
                if (focused != null && focused.GetType().Name.Contains("TextInput"))
                    return true;
            }
            return false;
        }
    }
}