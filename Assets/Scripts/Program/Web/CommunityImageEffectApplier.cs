using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CommunityImageEffectApplier : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Inactive Image whose VolFx settings are copied to community photos.")]
    private VolFxUIDitherEffect effectTemplate;

    [SerializeField]
    private bool applyToPostImages = true;

    [SerializeField]
    private bool applyToCommentImages = true;

    public void ApplyPostImage(Image target)
    {
        ApplyPostImage(target, 1f);
    }

    public void ApplyPostImage(Image target, float filterStrength)
    {
        Apply(target, applyToPostImages, filterStrength);
    }

    public void ApplyCommentImage(Image target)
    {
        Apply(target, applyToCommentImages, 1f);
    }

    private void Apply(Image target, bool enabledForTarget, float filterStrength)
    {
        if (target == null)
            return;

        VolFxUIDitherEffect targetEffect =
            target.GetComponent<VolFxUIDitherEffect>();

        float strength = Mathf.Clamp01(filterStrength);
        bool canApply = enabledForTarget
            && strength > 0f
            && target.sprite != null
            && effectTemplate != null
            && effectTemplate.Pattern != null
            && effectTemplate.Palette != null;

        if (!canApply)
        {
            if (targetEffect != null && targetEffect != effectTemplate)
                targetEffect.enabled = false;

            return;
        }

        if (targetEffect == null)
            targetEffect = target.gameObject.AddComponent<VolFxUIDitherEffect>();

        targetEffect.enabled = false;
        targetEffect.CopySettingsFrom(effectTemplate);
        targetEffect.Impact = effectTemplate.Impact * strength;
        targetEffect.enabled = true;
    }
}
