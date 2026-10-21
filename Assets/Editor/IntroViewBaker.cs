using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>One-time migration from the original UI builder. Existing artist edits are never overwritten.</summary>
public static class IntroViewBaker
{
    public const string PrefabPath = "Assets/Resources/Prefabs/Intro/Intro.prefab";
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [MenuItem("Tools/Swallow Diamond/Bake Missing Intro View")]
    public static void BakeMissingView()
    {
        if (File.Exists(PrefabPath))
        {
            Validate();
            return;
        }

        GameObject host = new GameObject("Intro View Authoring");
        host.SetActive(false);
        try
        {
            IntroSceneController controller = host.AddComponent<IntroSceneController>();
            Type type = typeof(IntroSceneController);
            object config = type.GetMethod("LoadConfig", PrivateInstance).Invoke(controller, null);
            type.GetField("config", PrivateInstance).SetValue(controller, config);
            // OS-created Fonts are temporary Unity objects and cannot be retained
            // by a prefab. A missing project font is filled by the runtime view.
            type.GetField("uiFont", PrivateInstance).SetValue(controller, FindPersistentChineseFont());
            type.GetMethod("BuildLegacyUi", PrivateInstance).Invoke(controller, null);
            IntroView view = host.GetComponentInChildren<IntroView>(true);
            if (view == null || !view.HasRequiredBindings) throw new InvalidOperationException("Intro view authoring bindings are incomplete.");
            view.name = "Intro";
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            if (PrefabUtility.SaveAsPrefabAsset(view.gameObject, PrefabPath) == null)
                throw new InvalidOperationException("Failed to save Intro.prefab.");
            AssetDatabase.SaveAssets();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }
        Validate();
    }

    public static void Validate()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        IntroView view = prefab != null ? prefab.GetComponent<IntroView>() : null;
        if (view == null || !view.HasRequiredBindings) throw new InvalidOperationException("Intro.prefab must contain a fully bound IntroView.");
        foreach (UnityEngine.UI.Text label in view.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            if (label.font != null && !EditorUtility.IsPersistent(label.font))
                throw new InvalidOperationException("Intro.prefab references a temporary font: " + label.name);
        Debug.Log("Intro native view validation passed.");
    }

    private static Font FindPersistentChineseFont()
    {
        // Prefer the shared runtime font folder, then other fonts imported by
        // the project. Do not copy fonts from the operating system into Assets.
        foreach (string path in AssetDatabase.FindAssets("t:Font", new[] { "Assets" })
                     .Select(AssetDatabase.GUIDToAssetPath)
                     .OrderBy(path => path.StartsWith("Assets/Resources/Fonts/", StringComparison.Ordinal) ? 0 : 1)
                     .ThenBy(path => path, StringComparer.Ordinal))
        {
            Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
            if (font != null && EditorUtility.IsPersistent(font) && font.HasCharacter('中') && font.HasCharacter('文'))
                return font;
        }
        return null;
    }
}
