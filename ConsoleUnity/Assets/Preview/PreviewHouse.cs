using System.Collections.Generic;
using UnityEngine;

public partial class LiveStagePreview
{
    // These are the original house meshes, measured from each world's stage lip.
    // The desk renders them without the Udon, colliders or extra video players.
    readonly Dictionary<string, Material> houseSurfaces = new Dictionary<string, Material>();

    readonly List<Renderer> cutawayRoofs=new List<Renderer>();

    void FitHouse(int hall, Transform holder)
    {
        string code = new[] { "Expo", "Wide", "Club" }[hall];
        foreach (Mesh mesh in Resources.LoadAll<Mesh>("ShowHalls/" + code))
        {
            string name = mesh.name;
            int split = name.LastIndexOf('-');
            string finish = split < 0 && name.StartsWith(code+" ")
                ? name.Substring(code.Length+1) : split < 0 ? name : name.Substring(split+1);
            if(finish.EndsWith(" open landing")) finish=finish.Substring(0,finish.Length-" open landing".Length);
            var renderer=MeshPart(holder,name,mesh,finish=="Scenic dimmer cells"?accentLamp:HouseSurface(finish));
            if(name.StartsWith("Exhibition roof bays-") || name.StartsWith("Inspection grid under flown acoustic return-") ||
               name.StartsWith("Flown return canopy-") || name.StartsWith("Club ceiling joists-")) cutawayRoofs.Add(renderer);
        }
        if (hall == 2) FitGalleryGlass(holder);
        float half = new[] { 30f, 19.2f, 7.65f }[hall];
        float back = new[] { -99f, -21f, -13f }[hall];
        float far = PrismVenueMounts.Depth[hall] + 2.5f;
        float top = new[] { 15f-PrismVenueMounts.DeckHeight[0], 7.05f, 4.95f }[hall];
        float rise = PrismVenueMounts.DeckHeight[hall];
        float centreZ = (far + back) * .5f;
        float centreY = (top - rise) * .5f;
        var wall = HouseSurface(hall == 2 ? "Oiled oak" : "Concrete");
        for (int side = -1; side <= 1; side += 2)
            Shape("House wall", PrimitiveType.Cube, new Vector3(side * (half+.10f), centreY, centreZ),
                new Vector3(.2f, top+rise, far-back), wall, holder);
        Shape("Upstage wall", PrimitiveType.Cube, new Vector3(0, centreY, far+.10f),
            new Vector3(half*2,top+rise,.2f), HouseSurface("Acoustic black"), holder);
    }

    void FitGalleryGlass(Transform holder)
    {
        const float left = -2.20f, right = 3.40f, z = -7.90f;
        var glass = Resources.Load<Material>("ShowHalls/Gallery glass");
        Shape("Clear gallery guard", PrimitiveType.Quad, new Vector3((left+right)*.5f,2.84f,z),
            new Vector3(right-left,1.13f,1),glass,holder);
        var steel = HouseSurface("Galvanised steel");
        foreach (float x in new[] { left, right })
        {
            Shape("End post", PrimitiveType.Cube, new Vector3(x,2.84f,z),new Vector3(.036f,1.15f,.055f),steel,holder);
            foreach (float y in new[] { 2.39f, 3.15f })
                Shape("Edge fixing", PrimitiveType.Cube, new Vector3(x,y,z-.015f),new Vector3(.094f,.044f,.054f),steel,holder);
        }
    }

    Material HouseSurface(string name)
    {
        Material surface;
        if (houseSurfaces.TryGetValue(name, out surface)) return surface;
        var color = new Color32(34,43,54,255);
        switch (name)
        {
            case "Speaker grille": color = new Color32(48,52,60,255); break;
            case "Graphite stage ply": color = new Color32(49,52,58,255); break;
            case "Concrete": color = new Color32(48,56,65,255); break;
            case "Galvanised steel": color = new Color32(83,97,108,255); break;
            case "Frosted aisle light": color = new Color32(100,162,169,255); break;
            case "Amber nosing": color = new Color32(147,101,49,255); break;
            case "Oiled oak": color = new Color32(68,48,39,255); break;
            case "Oxblood velour": color = new Color32(73,34,45,255); break;
            case "Acoustic black": color = new Color32(29,35,44,255); break;
        }
        surface = CreateMaterial(Shader.Find("Standard"), color);
        surface.SetFloat("_Glossiness", .24f);
        surface.EnableKeyword("_EMISSION");
        float emission = name == "Frosted aisle light" ? .68f : name == "Amber nosing" ? .38f : .19f;
        surface.SetColor("_EmissionColor", ((Color)color).linear * emission);
        houseSurfaces.Add(name,surface);
        return surface;
    }
}
