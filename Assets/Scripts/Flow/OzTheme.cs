using UnityEngine;

[CreateAssetMenu(menuName = "Diamond/Oz Theme")]
public sealed class OzTheme : ScriptableObject
{
    public Sprite EmeraldCity, Title, Parchment, Night, Ivory, Jade, Amber, Slate, Chip;
    public Sprite Note, Sound, Pulse, Star, Gear, Back, Retry, Undo;
    public Sprite ToggleOn, ToggleOff, Knob, Tile;
    public Sprite MenuCrest;
    [Header("Paper panel at 480 units wide")]
    [Range(10, 30)] public float sheetRadius = 16;
    [Range(0, 5)] public float sheetDepth = 2;
    [Range(4, 24)] public float sheetShadow = 13;
    public Color32 sheetPaper = new Color32(250, 235, 197, 255);
    public Color32 sheetTrim = new Color32(139, 101, 51, 255);
    [Range(1, 6)] public float pixelScale = 2;
    public Color veil = new Color32(6, 33, 45, 178);
    public Font font;
    public Font headingFont;
    [Header("Home artwork")]
    public Sprite Vine, Sunflower, Scrollwork, Cloud, Bough, Halo, Lustre, EdgeLight;
    public Sprite OrchardBranch, PathDaisies, TitleMeadow;
    public AnimationClip GrassBreeze;
    public AnimationClip CloudDrift, MoonPulse, StarGlint, LeafSway, TitleShine;

    public AnimationClip SpiritExpressions, SpiritBlink, WingLight, HearthLight, FireflyDrift;

    private static OzTheme current;
    public static OzTheme Current => current ? current : current = Resources.Load<OzTheme>("Config/OzTheme");
}
