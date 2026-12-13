using UnityEngine;

// Row-local fixture order, expressed from house left to house right. Angles in degrees,
// periods in beats. Every preview and venue feeds this evaluator the same patch and score.
public static class MotionProgram
{
    public const float FadeSeconds = .30f;

    public static int FixtureNumber(int rig, int id)
    {
        if (id < 0) return 0;
        if (rig == 0)
        {
            if (id < 4) return 1 + id;
            return id == 5 || id == 6 ? id : 0;
        }
        if (rig == 1)
        {
            if (id < 6) return 7 + id;
            return id >= 12 && id < 18 ? 13 + id - 12 : 0;
        }
        if (rig != 2 || id >= 32) return 0;
        int pair = Mathf.FloorToInt(Mathf.Abs(id % 16 - 7.5f));
        if ((pair + 1 + 2 * (id / 16)) % 4 < 2) return 0;
        // Each group of four rear heads contains two profiles and two wash heads.
        return 19 + 2 * (id / 4) + (id % 4 >= 2 ? 1 : 0);
    }

    public static bool Profile(int rig, int id)
    {
        return FixtureNumber(rig, id) != 0;
    }

    private static bool Selected(int rig, int id, int group, int count, int[] fixturePatch)
    {
        int number = FixtureNumber(rig, id);
        if (number == 0) return false;
        if (fixturePatch != null && fixturePatch[5] == 1)
        {
            int bit = number - 1;
            if ((fixturePatch[bit / 8] & (1 << (bit % 8))) == 0) return false;
        }
        int column = id % count;
        if (group == 1) return column < count / 2;
        if (group == 2) return column >= count / 2;
        if (group == 3) return column % 2 == 0;
        if (group == 4) return column % 2 == 1;
        bool inner = Mathf.Abs(2 * column + 1 - count) < count * .5f;
        if (group == 5) return inner;
        if (group == 6) return !inner;
        return true;
    }

    private static int OrderKey(int column, int count, int order)
    {
        if (order == 1) return count - 1 - column;
        if (order == 0) return column;
        int radius = Mathf.Abs(2 * column + 1 - count);
        // Centre pairs are ordered house-left then house-right within each radius.
        return (order == 2 ? radius : count - radius) * 2 + (column >= count / 2 ? 1 : 0);
    }

    public static float Lane(int[] p, int rig, int id)
    {
        return LaneForPatch(p, rig, id, null);
    }

    public static float LaneForPatch(int[] p, int rig, int id, int[] fixturePatch)
    {
        int count = rig == 0 ? 4 : rig == 1 ? 6 : 16;
        if (!Selected(rig, id, p[1], count, fixturePatch)) return -1f;
        int first = id / count * count;
        int key = OrderKey(id % count, count, p[2]);
        int rank = 0, selected = 0;
        for (int j = 0; j < count; j++)
        {
            if (!Selected(rig, first + j, p[1], count, fixturePatch)) continue;
            if (OrderKey(j, count, p[2]) < key) rank++;
            selected++;
        }
        int blockSize = Mathf.Clamp(p[3], 1, 8);
        int blocks = (selected + blockSize - 1) / blockSize;
        int block = rank / blockSize;
        int wings = Mathf.Clamp(p[4], 1, Mathf.Min(4, blocks));
        int wing = block * wings / blocks;
        int begin = (wing * blocks + wings - 1) / wings;
        int end = ((wing + 1) * blocks + wings - 1) / wings;
        float lane = end - begin > 1 ? (float)(block - begin) / (end - begin - 1) : 0f;
        return (wing & 1) == 0 ? lane : 1f - lane;
    }

    public static float Wave(int shape, float phase)
    {
        float t = Mathf.Repeat(phase, 1f);
        if (shape == 0) return 0f;
        if (shape == 1) return Mathf.Sin(2f * Mathf.PI * t);
        if (shape == 4) return 2f * t - 1f;
        if (shape == 5) return 1f - 2f * t;
        float triangle = 1f - 4f * Mathf.Abs(Mathf.Repeat(t + .25f, 1f) - .5f);
        if (shape == 2) return triangle;
        return Mathf.SmoothStep(-1f, 1f, .5f + .5f * triangle);
    }

    private static float Phase(double beat, int rate, int offset, float laneOffset)
    {
        double period = .5d * (1 << Mathf.Clamp(rate, 0, 7));
        return (float)((beat % period) / period) + offset / 255f - laneOffset;
    }

    public static bool HasTravel(int[] p)
    {
        return p[5]!=0 && p[9]!=0 || p[6]!=0 && p[10]!=0;
    }

    public static Vector4 Sample(int[] p, float lane, double beat)
    {
        if (lane < 0f || p[0] == 0) return Vector4.zero;
        float offset = lane * p[15] / 255f;
        float pan = p[7] - 90 + p[9] * Wave(p[5], Phase(beat, p[11], p[13], offset));
        float tilt = p[8] - 90 + p[10] * Wave(p[6], Phase(beat, p[12], p[14], offset));
        return new Vector4(pan, tilt, Mathf.Clamp01(p[0] * .01f), 0f);
    }

    // During a take, capture the *displayed* angles and influence. Subsequent edits
    // during this take start there too. Timecode drives waves, wall time drives the take.
    public static bool Tick(int[] p, int[] previous, int rig, float[] lanes, Vector4[] source,
        Vector4[] output, double beat, float now, ref bool ready, ref float changedAt)
    {
        return TickPatched(p, previous, null, null, rig, lanes, source, output, beat, now, ref ready, ref changedAt);
    }

    // A zero-time GO must bypass receiver frame throttles even for an identical base cue.
    public static bool PendingSnap(int[] p, int[] previous, int[] fixturePatch, int[] lastPatch)
    {
        if (fixturePatch[6] != 0) return false;
        for (int i = 0; i < 16; i++) if (p[i] != previous[i]) return true;
        for (int i = 0; i < 7; i++) if (fixturePatch[i] != lastPatch[i]) return true;
        return false;
    }

    public static bool TickPatched(int[] p, int[] previous, int[] fixturePatch, int[] lastPatch,
        int rig, float[] lanes, Vector4[] source, Vector4[] output, double beat, float now,
        ref bool ready, ref float changedAt)
    {
        bool changed = !ready;
        bool rebuildLanes = !ready;
        float duration = FadeSeconds;
        if (fixturePatch != null)
        {
            duration = Mathf.Clamp(fixturePatch[6], 0, 100) * .1f;
            for (int i = 0; i < 7; i++)
            {
                if (fixturePatch[i] == lastPatch[i]) continue;
                lastPatch[i] = fixturePatch[i];
                if (i < 5 && fixturePatch[5] == 0) continue;
                if (i < 6) rebuildLanes = true;
                changed = true;
            }
        }
        for (int j = 0; j < 16; j++)
        {
            if (p[j] == previous[j]) continue;
            if (j >= 1 && j <= 4) rebuildLanes = true;
            previous[j] = p[j];
            changed = true;
        }
        if (changed)
        {
            changedAt = ready ? now : now - duration;
            for (int i = 0; i < output.Length; i++)
            {
                source[i] = output[i];
                if (rebuildLanes) lanes[i] = LaneForPatch(p, rig, i, fixturePatch);
            }
            ready = true;
        }
        if (!changed && p[0] == 0 && changedAt == -9999f) return false;
        float t = duration <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - changedAt) / duration));
        for (int i = 0; i < output.Length; i++)
        {
            Vector4 next = Sample(p, lanes[i], beat);
            Vector4 old = source[i];
            if (t < 1f)
            {
                if (next.z <= 0f) { next.x = old.x; next.y = old.y; }
                if (old.z > 0f)
                {
                    next.x = old.x + Mathf.DeltaAngle(old.x, next.x) * t;
                    next.y = old.y + Mathf.DeltaAngle(old.y, next.y) * t;
                }
                next.z = Mathf.Lerp(old.z, next.z, t);
            }
            output[i] = next;
        }
        if (t >= 1f && p[0] == 0) changedAt = -9999f;
        return true;
    }

    // Weight blends from the running cue into an independent, calibrated stage home.
    // At full takeover, motion no longer inherits or multiplies the cue's movement.
    public static Vector3 Aim(Vector4 pose, Vector3 origin, Vector3 cue, Vector3 low, Vector3 high, float lane)
    {
        if (pose.z <= 0f) return cue;
        Vector3 home = new Vector3(Mathf.Lerp(low.x, high.x, .5f + .18f * lane),
            high.y + .018f, Mathf.Lerp(low.z, high.z, .44f));
        Vector3 neutral = home - origin, native = cue - origin;
        float reach = Mathf.Max(.25f, neutral.magnitude);
        float pan = Mathf.Atan2(neutral.x, neutral.z) + pose.x * Mathf.Deg2Rad;
        float tilt = Mathf.Asin(Mathf.Clamp(neutral.y / reach, -1f, 1f)) + pose.y * Mathf.Deg2Rad;
        Vector3 programmed = new Vector3(Mathf.Sin(pan) * Mathf.Cos(tilt), Mathf.Sin(tilt), Mathf.Cos(pan) * Mathf.Cos(tilt));
        if (pose.z >= .99999f) return origin + reach * programmed;
        return origin + Vector3.Slerp(native, programmed * reach, pose.z);
    }

    // The pan trunnion stays horizontal even when tilt passes through the nadir.
    // A projected world-up vector alone changes sign at that point.
    public static Vector3 HeadUp(Vector4 pose, Vector3 origin, Vector3 ray, Vector3 low, Vector3 high, float lane, Vector3 legacyUp)
    {
        if (pose.z <= 0f) return legacyUp;
        float homeX = Mathf.Lerp(low.x, high.x, .5f + .18f * lane) - origin.x;
        float homeZ = Mathf.Lerp(low.z, high.z, .44f) - origin.z;
        float pan = Mathf.Atan2(homeX, homeZ) + pose.x * Mathf.Deg2Rad;
        Vector3 axle = new Vector3(Mathf.Cos(pan), 0f, -Mathf.Sin(pan));
        Vector3 dir = ray.normalized;
        Vector3 prescribed = Vector3.Cross(dir, axle);
        if (prescribed.sqrMagnitude < .00001f) return legacyUp;
        prescribed.Normalize();
        Vector3 old = Vector3.ProjectOnPlane(legacyUp, dir);
        if (pose.z >= .99999f || old.sqrMagnitude < .00001f) return prescribed;
        old.Normalize();
        return Quaternion.AngleAxis(pose.z * Vector3.SignedAngle(old, prescribed, dir), dir) * old;
    }

    // Select the first real deck, ceiling or scenic-wing surface met by this ray.
    // A free-air ray keeps its throw and draws no projection.
    public static Vector3 Land(Vector3 origin, Vector3 target, Vector3 deckLo, Vector3 deckHi,
        Vector3 roofLo, Vector3 roofHi, Vector3 leftLo, Vector3 leftHi, Vector3 rightLo, Vector3 rightHi,
        out Vector3 normal)
    {
        Vector3 ray = (target - origin).normalized;
        normal = Vector3.zero;
        float near = 99999f;
        if (Mathf.Abs(ray.y) > .007f)
        {
            bool roof = ray.y > 0f;
            Vector3 lo = roof ? roofLo : deckLo, hi = roof ? roofHi : deckHi;
            float height = roof ? lo.y - .018f : hi.y + .018f;
            float d = (height - origin.y) / ray.y;
            Vector3 h = origin + ray * d;
            if (d > .20f && h.x >= lo.x && h.x <= hi.x && h.z >= lo.z && h.z <= hi.z)
            {
                near = d;
                normal = roof ? Vector3.down : Vector3.up;
            }
        }
        if (ray.z > .007f)
        {
            for (int side = 0; side < 2; side++)
            {
                Vector3 lo = side == 0 ? leftLo : rightLo, hi = side == 0 ? leftHi : rightHi;
                float d = (lo.z - .013f - origin.z) / ray.z;
                Vector3 h = origin + ray * d;
                if (d <= .20f || d >= near || h.x < lo.x || h.x > hi.x || h.y < lo.y || h.y > hi.y) continue;
                near = d;
                normal = Vector3.back;
            }
        }
        return near < 99999f ? origin + ray * near : target;
    }
}
