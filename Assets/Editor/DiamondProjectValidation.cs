using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class DiamondProjectValidation
{
    // Entry point for CI and local batch validation. This also materializes the
    // initial native assets; subsequent runs preserve existing artist edits.
    public static void PrepareAndValidate()
    {
        DiamondPresentationBaker.BakeMissingAssets();
        IntroViewBaker.BakeMissingView();
        GameplayRegressionChecks.RunAll();
        ValidateAssets();
        AssetDatabase.SaveAssets();
        Debug.Log("DIAMOND PROJECT VALIDATION PASSED");
    }

    [MenuItem("Tools/Swallow Diamond/Validate Native Assets and Scenes")]
    public static void ValidateAssets()
    {
        var skin=Resources.Load<OzTheme>("Config/OzTheme");
        if (!skin) throw new InvalidOperationException("OzTheme is missing");
        foreach (var face in new[] { skin.font, skin.headingFont })
        {
            if (!face || !(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(face)) is TrueTypeFontImporter importer)
                || !importer.includeFontData || !face.dynamic)
                throw new InvalidOperationException("OzTheme requires two embedded dynamic fonts.");
            foreach (char glyph in "开始游戏已完成剩余步橄榄关卡通关设置下一关LevelClear0123456789 /›✓")
                if (!face.HasCharacter(glyph))
                    throw new InvalidOperationException($"{face.name} lacks glyph {glyph}.");
        }
        foreach (var field in typeof(OzTheme).GetFields())
        {
            if (field.FieldType!=typeof(Sprite)) continue;
            var sprite=field.GetValue(skin) as Sprite;
            if (!sprite || sprite.texture.filterMode!=FilterMode.Point)
                throw new InvalidOperationException("Missing or non-pixel sprite: "+field.Name);
        }
        foreach (var sprite in new[]{skin.Night,skin.Jade,skin.Amber,skin.Ivory,skin.Parchment,skin.Slate,skin.Chip,skin.ToggleOn,skin.ToggleOff,skin.Knob})
            if (sprite.border==Vector4.zero) throw new InvalidOperationException("Missing nine-slice border: "+sprite.name);
        foreach(var clip in new[]{skin.CloudDrift,skin.LeafSway,skin.MoonPulse,skin.StarGlint,skin.TitleShine,
            skin.SpiritExpressions,skin.SpiritBlink,skin.WingLight,skin.HearthLight,skin.FireflyDrift,skin.GrassBreeze})
            if(!clip || !clip.legacy || clip.length<=0 || clip.wrapMode!=WrapMode.Loop)
                throw new InvalidOperationException("Missing or invalid looping home animation: "+clip);
        foreach(string part in new[]{"Home","Sheet","Focus","Cell","Active","Rule","On","Off","Gear","Restart",
                "Undo","Arrow","Board","Selection","Corner","Modal","Glass","Complete","Seal"})
            if(!Resources.Load<Sprite>("Art/Sprites/Oz/Dusk"+part))
                throw new InvalidOperationException("Missing Dusk sprite: "+part);
        IntroViewBaker.Validate();
        ValidateAnimationContracts();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            CheckMissingScripts(prefab, path);
        }

        string[] soundTypes = { "bgm", AudioSfx.Start, AudioSfx.UI, AudioSfx.Move, AudioSfx.Target, AudioSfx.Win, AudioSfx.Chapter, AudioSfx.Pickup, AudioSfx.Blocked, AudioSfx.Undo };
        AudioConfig audio = Resources.Load<AudioConfig>("Config/AudioConfig");
        if (audio == null) throw new InvalidOperationException("AudioConfig is missing.");
        foreach (string type in soundTypes)
            if (!audio.TryGetClip(type, out AudioClip clip) || clip == null) throw new InvalidOperationException("AudioConfig clip missing: " + type);
        if (audio.entries.Where(entry => entry != null).GroupBy(entry => entry.soundType).Any(group => group.Count() > 1))
            throw new InvalidOperationException("AudioConfig has duplicate sound types.");

        // Inspect additively without replacing or saving the user's open scenes.
        Scene originalActiveScene = SceneManager.GetActiveScene();
        foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes.Where(entry => entry.enabled))
        {
            if (!File.Exists(entry.path)) throw new InvalidOperationException("Build scene missing: " + entry.path);
            Scene scene = SceneManager.GetSceneByPath(entry.path);
            bool alreadyLoaded = scene.IsValid() && scene.isLoaded;
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Additive);
            try { foreach (GameObject root in scene.GetRootGameObjects()) CheckMissingScripts(root, entry.path); }
            finally
            {
                if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true);
                if (originalActiveScene.IsValid() && originalActiveScene.isLoaded) SceneManager.SetActiveScene(originalActiveScene);
            }
        }
        Debug.Log($"Native prefabs, {soundTypes.Length} audio bindings and four build scenes passed validation.");
    }

    private static void ValidateAnimationContracts()
    {
        AnimatorController chapter = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Art/Animation/Menu/ChapterButton/ChapterButton.controller");
        if (chapter == null) throw new InvalidOperationException("Chapter Animator controller is missing.");
        AnimatorStateMachine machine = chapter.layers[0].stateMachine;
        string[] names = { "Lock", "Unlock", "Finish", "LockToUnlock", "UnlockToFinish" };
        foreach (string name in names)
            if (!machine.states.Any(state => state.state.name == name)) throw new InvalidOperationException("Chapter Animator state missing: " + name);
        if (machine.anyStateTransitions.Any(transition => transition.conditions.Length == 0 && !transition.hasExitTime))
            throw new InvalidOperationException("An unconditional Chapter AnyState transition would interrupt the selected chapter state.");

        GameObject button = new GameObject("Button Animation Validation", typeof(RectTransform));
        GameObject arrow = null;
        try
        {
            AnimationClip pressed = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Art/Animation/UI/ButtonPressed.anim");
            pressed.SampleAnimation(button, 0.5f);
            if (Mathf.Abs(button.transform.localScale.x - 0.9f) > 0.001f) throw new InvalidOperationException("Button press curve is not bound to the visual scale.");
            UiAnimationConfig config = Resources.Load<UiAnimationConfig>("Config/UiAnimationConfig");
            arrow = UnityEngine.Object.Instantiate(config.unlockArrowPrefab);
            AnimationClip pulse = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Art/Animation/UI/UnlockArrowPulse.anim");
            pulse.SampleAnimation(arrow, 0.225f);
            RectTransform visual = arrow.transform.Find("Visual") as RectTransform;
            if (visual == null || Mathf.Abs(visual.anchoredPosition.x - 20f) > 0.001f) throw new InvalidOperationException("Unlock arrow pulse is not bound to the visual offset.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(button);
            if (arrow != null) UnityEngine.Object.DestroyImmediate(arrow);
        }
        Debug.Log("Chapter state contracts and native button/arrow animation bindings passed validation.");
    }

    private static void CheckMissingScripts(GameObject root, string source)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) > 0)
                throw new InvalidOperationException("Missing component in " + source + ": " + child.name);
    }
}
