using UnityEngine;

[CreateAssetMenu(fileName = "UiAnimationConfig", menuName = "Swallow Diamond/UI Animation Config")]
public sealed class UiAnimationConfig : ScriptableObject
{
    public RuntimeAnimatorController buttonPressController;
    public GameObject unlockArrowPrefab;
}
