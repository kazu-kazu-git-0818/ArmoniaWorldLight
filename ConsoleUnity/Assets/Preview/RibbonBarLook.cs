using UnityEngine;

public static class RibbonBarLook
{
    public static void Write(MaterialPropertyBlock properties, int palette, int scheme, int mode,
        int level, int bloom, int flash, float beat)
    {
        float hue, saturation, value;
        Color.RGBToHSV(PrismColors.Base(palette), out hue, out saturation, out value);
        properties.SetVector("_Gel", new Vector4(hue, saturation, value, 0));
        properties.SetFloat("_Scheme", scheme);
        properties.SetFloat("_Mode", mode);
        properties.SetFloat("_Level", Mathf.Clamp01(level * .01f));
        properties.SetFloat("_Bloom", Mathf.Clamp01(bloom * .01f));
        properties.SetFloat("_Flash", Mathf.Clamp01(flash * .01f));
        properties.SetFloat("_Beat", beat);
    }
}
