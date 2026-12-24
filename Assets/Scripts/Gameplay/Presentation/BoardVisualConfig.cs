using UnityEngine;

[CreateAssetMenu(fileName = "BoardVisualConfig", menuName = "Swallow Diamond/Board Visual Config")]
public sealed class BoardVisualConfig : ScriptableObject
{
    [Header("Shared background")]
    public bool overrideBackgroundColor = true;
    public Color backgroundColor = Color.white;
    public Sprite backgroundSprite;

    [Header("Cells")]
    public Sprite boardCellSprite;
    public bool overrideCellTint = true;
    public Color cellTint = Color.white;

    [Header("Baked fallback tiles (row-major, bottom to top)")]
    [Min(1)] public int variantColumns = 16;
    [Min(1)] public int variantRows = 16;
    public Sprite[] fallbackCellSprites = System.Array.Empty<Sprite>();

    [Header("Gameplay overlays")]
    public Sprite targetCornerSprite;
    public Sprite diamondHighlightSprite;
    [Header("Selected spirit trail")]
    public AnimationClip spiritTrailPulse;
    [Min(.2f)] public float trailIntervalSeconds = 1.1f;
    [Min(.5f)] public float trailCellsPerSecond = 4.2f;
    [Min(.5f)] public float trailBeamCells = 3.2f;

    [Header("Completion")]

    [Min(0.1f)] public float completionDisplaySeconds = 0.85f;

    [Range(.12f,.6f)] public float colorSlideSeconds = .30f;

    [Header("Movement feedback")]
    [Min(0.01f)] public float moveSeconds = 0.18f;
    [Min(0.01f)] public float undoSeconds = 0.09f;
    [Min(0.01f)] public float downSeconds = 0.55f;
    [Min(0.01f)] public float targetSeconds = 2f;
    [Min(0.01f)] public float activePieceScale = 1.08f;
    public AnimationCurve movementEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    public Sprite GetFallbackCell(int row, int column)
    {
        if (fallbackCellSprites == null || fallbackCellSprites.Length == 0)
        {
            return null;
        }

        int columns = Mathf.Max(1, variantColumns);
        int rows = Mathf.Max(1, variantRows);
        int index = ((row % rows + rows) % rows) * columns + (column % columns + columns) % columns;
        return index < fallbackCellSprites.Length ? fallbackCellSprites[index] : fallbackCellSprites[0];
    }
}
