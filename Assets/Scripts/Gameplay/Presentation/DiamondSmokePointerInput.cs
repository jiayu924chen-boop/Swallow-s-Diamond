#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.EventSystems;

// Feeds screen coordinates through the same mouse input module used by the player.
public sealed class DiamondSmokePointerInput : BaseInput
{
    public Vector2 position;
    public bool pressed;
    public bool released;
    public override Vector2 mousePosition => position;
    public override bool mousePresent => true;
    public override bool GetMouseButtonDown(int button) => button == 0 && pressed;
    public override bool GetMouseButtonUp(int button) => button == 0 && released;
}
#endif
