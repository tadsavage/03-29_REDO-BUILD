using UnityEngine;

/// <summary>Optional extras for one avatar part in the creator. The part itself (mesh, slot, gender, NSFW tag) lives in the AOD and is not repeated here;
/// a part without one of these shows its own name, a rendered thumbnail, and is free from the start. Put them under Resources/<see cref="ResourceFolder"/>.</summary>
[CreateAssetMenu(fileName = "AvatarItem", menuName = "Modular Avatar/Creator Item Data")]
public class AvatarItemData : ScriptableObject
{
    public const string ResourceFolder = "AvatarItems";

    [Tooltip("Used by UnlockAchievementItem, e.g. 24_hour_vet_helmet.")]
    public string itemID;
    public string displayName;
    [Tooltip("The part's object name in the AOD, e.g. Neutral_Hat_HardhatViking.")]
    public string partObjectName;
    [Tooltip("Empty = a picture of the part is rendered.")]
    public Sprite icon;
    public bool isUnlockedByDefault = true;
    [Tooltip("Shown on the locked tile, e.g. Survive your first 24 hours.")]
    public string unlockHint;

    public bool IsUnlocked => isUnlockedByDefault || AvatarUnlockManager.IsUnlocked(itemID);
}
