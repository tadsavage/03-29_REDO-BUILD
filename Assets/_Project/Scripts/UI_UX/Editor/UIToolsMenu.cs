#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Shortcuts in the Unity Editor's Tools > UI menu to open the standalone HTML UI planning tools stored under &lt;project&gt;/Tools/.
/// </summary>
public static class UIToolsMenu
{
    private static void OpenTool(string fileName)
    {
        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? "";
        string fullPath = Path.Combine(projectRoot, "Tools", fileName);
        if (!File.Exists(fullPath))
        {
            EditorUtility.DisplayDialog("Tool Not Found", $"Could not find:\n{fullPath}", "OK");
            return;
        }
        Application.OpenURL("file:///" + fullPath.Replace('\\', '/'));
    }

    [MenuItem("Tools/UI/Open UI Architecture Mapper")]
    public static void OpenUIArchitectureMapper() => OpenTool("ui_architecture_mapper.html");

    [MenuItem("Tools/UI/Open Keybinds Map")]
    public static void OpenKeybindsMap() => OpenTool("keybinds_map.html");

    [MenuItem("Tools/UI/Open Button Hierarchy Map")]
    public static void OpenButtonHierarchyMap() => OpenTool("button_hierarchy_map.html");
}
#endif
