using UnityEngine;

// Shared by the VRChat receiver and the Windows preview. Hue positions are spatial,
// so a held colour stays still even while the fixture's aim or aperture moves.
public static class PrismColors
{
    public static Color Base(int palette)
    {
        switch (palette)
        {
            case 0: return new Color(1f, .55f/1.50f, .12f/1.50f);
            case 1: return new Color(1f, .09f/1.65f, .35f/1.65f);
            case 2: return new Color(.20f/1.65f, .52f/1.65f, 1f);
            case 3: return new Color(.54f/1.55f, .18f/1.55f, 1f);
            case 4: return new Color(.04f/1.13f, 1f, .98f/1.13f);
            default: return Color.white;
        }
    }

    public static Color Gel(int palette, int scheme, int fixture, int total, Color previous)
    {
        if (scheme == 0) return previous;
        Color root = Base(palette);
        if (scheme == 1) return root;
        float h, s, v;
        Color.RGBToHSV(root, out h, out s, out v);
        if (s < .01f) { h = 210f/360f; s = .34f; }
        float hue = scheme == 2 ? h + (fixture % 3 - 1) / 12f : h + fixture / (float)Mathf.Max(1,total);
        return Color.HSVToRGB(Mathf.Repeat(hue,1f), scheme == 2 ? s : .88f, 1f);
    }
}
