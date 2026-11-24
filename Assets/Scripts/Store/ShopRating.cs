using UnityEngine;

// Track the store rating in tenths of a star for gradual progress.
public sealed class ShopRating : MonoBehaviour
{
    static readonly int FillAmount = Shader.PropertyToID("_FillAmount");

    [SerializeField] MeshRenderer[] signStars;
    MaterialPropertyBlock starProperties;
    int tenths;
    public float Stars => tenths / 10f;

    void Awake()
    {
        starProperties = new MaterialPropertyBlock();
        Refresh();
    }

    // Keep the score between zero and five stars and refresh the storefront sign.
    public void AdjustTenths(int change)
    {
        tenths = Mathf.Clamp(tenths + change, 0, 50);
        Refresh();
    }

    void Refresh()
    {
        // Each star fills from left to right as the rating crosses its range.
        for (int index = 0; index < signStars.Length; index++)
        {
            var star = signStars[index];
            star.GetPropertyBlock(starProperties);
            starProperties.SetFloat(FillAmount, Mathf.Clamp01(Stars - index));
            star.SetPropertyBlock(starProperties);
        }
    }
}
