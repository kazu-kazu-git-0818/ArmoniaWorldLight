using UnityEngine;
using UnityEngine.UI;

public sealed class PrismOrbitGlyph : MaskableGraphic
{
    public int mode;
    float position = -1f;
    int section = -1;
    float throwDepth=1f, movement=1f;

    public void SetSection(int cue, float depth, float speed)
    {
        int next=PrismShowMotion.IsSection(cue,mode)?cue:-1;
        if(next==section && Mathf.Approximately(throwDepth,depth) && Mathf.Approximately(movement,speed))return;
        section=next;throwDepth=depth;movement=speed;
        SetVerticesDirty();
    }
    static readonly Color32 Track = new Color32(140, 178, 170, 255);
    static readonly Color32 SecondTrack = new Color32(126, 160, 199, 255);
    static readonly Color32 Leading = new Color32(200, 255, 226, 255);

    public void SetPosition(float next)
    {
        if (Mathf.Approximately(position, next)) return;
        position = next;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = GetPixelAdjustedRect();
        Vector2 scale = new Vector2(r.width * .41f, r.height * .36f);
        int curves = mode == 2 || section>=0 ? 2 : 1;
        for (int curve = 0; curve < curves; curve++)
        {
            Vector2 previous = r.center + Vector2.Scale(Point(0f, curve), scale);
            for (int step = 1; step <= 48; step++)
            {
                Vector2 next = r.center + Vector2.Scale(Point(step / 48f, curve), scale);
                Vector2 normal = Vector2.Perpendicular((next - previous).normalized);
                Quad(mesh, previous - normal, previous + normal, next + normal, next - normal,
                     curve == 0 ? Track : SecondTrack);
                previous = next;
            }
            if (position >= 0f)
            {
                Vector2 point = r.center + Vector2.Scale(Point(position, curve), scale);
                float radius = 3.4f;
                Quad(mesh, point + Vector2.left * radius, point + Vector2.up * radius,
                     point + Vector2.right * radius, point + Vector2.down * radius, Leading);
            }
        }
    }

    Vector2 Point(float t, int strand)
    {
        if(section>=0)
        {
            // The two dots are the outer stage-left/right pools in deck coordinates.
            int beats=PrismShowMotion.SectionBeats(section,0);
            Vector2 floor=PrismShowMotion.SectionFloor(section,strand==0?-1f:1f,0f,0,throwDepth,movement,t*beats);
            return new Vector2(floor.x,2f*(floor.y-.5f));
        }
        float a = t * Mathf.PI * 2f;
        if (mode == 2)
        {
            float offset = strand * Mathf.PI;
            return new Vector2(Mathf.Sin(a * 2 + offset) * .58f + Mathf.Cos(a) * .40f,
                               Mathf.Sin(a) * .88f + Mathf.Cos(a * 2 + offset) * .12f);
        }
        if (mode == 3) return new Vector2(Mathf.Sin(a), Mathf.Sin(a * 2f) * .80f);
        float radius = mode == 4 ? .72f + .27f * Mathf.Cos(3f * a) : .95f;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
    }

    static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
    {
        int first = mesh.currentVertCount;
        mesh.AddVert(a, tint, Vector2.zero);
        mesh.AddVert(b, tint, Vector2.zero);
        mesh.AddVert(c, tint, Vector2.zero);
        mesh.AddVert(d, tint, Vector2.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }
}
