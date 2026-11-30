using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class VirtualRoad : MonoBehaviour
{
    protected static List<VirtualRoad> roads = new List<VirtualRoad>();

    public static List<VirtualRoad> Roads => roads;

    public static int ActiveId = 0;
    public static VirtualRoad GetVirtualRoad()
    {
        if (roads.Count > 0)
            return ActiveId > 0 ? roads.Find(r => r.trackId == ActiveId) : roads[0];
        else
            return null;
    }

    [SerializeField]
    protected int trackId = 0;

    //public int TrackId => trackId;

    [SerializeField]
    [Tooltip("true for circuit tracks")]
    protected bool looped = true;

    public bool Looped => looped;

    [SerializeField]
    [Tooltip("If track allows traffic")]
    [Obsolete("Possibly unused")]
    protected bool traffic = true;

    //public bool Traffic => traffic;

    [SerializeField]
    private VirtualRoadMarksMode marksMode = VirtualRoadMarksMode.Steps;
    public VirtualRoadMarksMode MarksMode { get { return marksMode; } set { marksMode = value; } }

    [SerializeField]
    protected bool isSub = false;

    [SerializeField]
    protected bool hasStartPoint = false;
    public bool HasStartPoint { get => hasStartPoint; set => hasStartPoint = value; }

    [SerializeField]
    protected Vector3 startPoint;

    public Vector3 StartPoint { get => startPoint; set => startPoint = value; }

    public VirtualRoadPart[] parts = null;

    float[] distances = null; // Length of distances = Length of parts

    public static event Action<VirtualRoad> OnVirtualRoadCreated;

    public static event Action<VirtualRoad> OnVirtualRoadDestroyed;

    // Static state survives entering Play Mode when domain reload is disabled
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        roads = new List<VirtualRoad>();
        ActiveId = 0;
    }

    protected virtual void Awake()
    {
        if (!isSub)
        {
            roads.Add(this);
            OnVirtualRoadCreated?.Invoke(this);
        }
    }

    protected virtual void OnDestroy()
    {
        if (!isSub)
        {
            roads.Remove(this);
            OnVirtualRoadDestroyed?.Invoke(this);
        }
    }

    public VirtualRoadPart GetPart(int i)
    {
        if (parts.Length == 0) return null;
        while (i < 0)
            i += parts.Length;
        return parts[i % parts.Length];
    }

    public int NormalizeStep(int step)
    {
        if (parts.Length == 0) return step;
        while (step < 0)
            step += parts.Length;
        return step % parts.Length;
    }

    /// <summary>
    /// Recomputes forward (and optionally side) from part positions. Extra sections get the part's directions.
    /// Open roads use one-sided differences at the ends instead of wrapping around.
    /// </summary>
    public void Recalculate(bool withSide = true)
    {
        InvalidateDistances();
        if (parts == null || parts.Length < 2) return;
        int n = parts.Length;
        for (int i = 0; i < n; i++)
        {
            int next = looped || i < n - 1 ? i + 1 : i;
            int cur = looped || i < n - 1 ? i : i - 1;
            parts[i].forward = (GetPart(next).position - GetPart(cur).position).normalized;
        }
        for (int i = 0; i < n; i++)
        {
            if (withSide)
            {
                Vector3 prevForward = looped || i > 0 ? GetPart(i - 1).forward : parts[i].forward;
                parts[i].side = Vector3.Cross(Vector3.up, (parts[i].forward + prevForward).normalized).normalized;
            }
            if (parts[i].MultipleSections)
                foreach (var s in parts[i].ExtraSections)
                {
                    s.forward = parts[i].forward;
                    if (withSide) s.side = parts[i].side;
                }
        }
    }

    public void SetLooped(bool isLooped)
    {
        looped = isLooped;
    }

    /// <summary>Reverses the driving direction (order, forward and side of every part and section).</summary>
    public virtual void Reverse()
    {
        parts = parts.Reverse().ToArray();
        foreach (var p in parts)
        {
            p.forward = -p.forward;
            p.side = -p.side;
            if (p.MultipleSections)
                foreach (var s in p.ExtraSections) { s.forward = -s.forward; s.side = -s.side; }
        }
        InvalidateDistances();
    }


    public virtual Bounds GetBounds()
    {
        Bounds b = new Bounds();
        if (parts.Length > 0)
        {
            b = new Bounds(parts[0].position, Vector3.zero);
            for (int i = 1; i < parts.Length; i++)
            {
                b.Encapsulate(parts[i].position);
            }
            return b;
        }
        return b;
    }

    #region Distance tools

    /// <summary>Call after changing <see cref="parts"/> positions yourself (Recalculate/Reverse/ApplyTransform do it).</summary>
    public void InvalidateDistances()
    {
        distances = null;
    }

    /// <summary>distances[i] = road length from part 0 to the end of segment i (part i to part i+1).
    /// An open road has no closing segment, so its last entry equals the previous one.</summary>
    protected void CheckInitDistances()
    {
        if (distances == null || distances.Length != parts.Length)
        {
            distances = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                bool closing = i == parts.Length - 1;
                float seg = closing && !looped ? 0 : Vector3.Distance(parts[i].position, parts[(i + 1) % parts.Length].position);
                distances[i] = (i > 0 ? distances[i - 1] : 0) + seg;
            }
        }
    }

    public void ClampDistance(ref float distance)
    {
        CheckInitDistances();
        if (distance < 0)
            distance += distances[distances.Length - 1];

        if (distance > distances[distances.Length - 1])
            distance -= distances[distances.Length - 1];
    }

    /// <summary>Index of the part AHEAD of the given distance (the end of the segment it falls in).
    /// Use <see cref="GetPartAtDist"/> for the fractional index of the part behind.</summary>
    public int GetPartAt(float dist)
    {
        ClampDistance(ref dist);
        for (int i = 0; i < distances.Length; i++)
        {
            if (distances[i] > dist)
                return (i + 1) % distances.Length;
        }
        return 0;
    }

    /// <summary>
    /// float version for GetPartAt
    /// </summary>
    /// <param name="dist"></param>
    /// <returns></returns>
    public float GetPartAtDist(float dist)
    {
        ClampDistance(ref dist);
        for (int i = 0; i < distances.Length; i++)
        {
            float progr = 0;
            if (distances[i] > dist)
            {
                var prev = (i > 0 ? distances[i - 1] : 0);
                if (distances[i] > prev)
                    progr = (dist - prev) / (distances[i] - prev);
                return (i + progr) % distances.Length;
            }
        }
        return 0;
    }

    public float GetDistance(float step)
    {
        CheckInitDistances();
        var loopedStep = (step % distances.Length);
        if (loopedStep < 0) loopedStep += distances.Length;
        var pr = Mathf.FloorToInt(loopedStep);
        var diff = loopedStep - pr;
        return Mathf.Lerp(pr > 0 ? distances[pr - 1] : 0, distances[pr], diff);
    }

    public virtual float CalcRoadDistance()
    {
        float dist = 0;
        for (int i = 0; i < (looped ? parts.Length : parts.Length - 1); i++)
        {
            var p1 = transform.TransformPoint(GetPart(i).position);
            var p2 = transform.TransformPoint(GetPart(i + 1).position);
            dist += Vector3.Distance(p1, p2);
        }
        return dist;
    }

    #endregion

    #region Service tools
    /// <summary>Bakes this object's local position/rotation/scale into the parts and resets the local transform.</summary>
    public void ApplyTransform()
    {
        Matrix4x4 local = Matrix4x4.TRS(transform.localPosition, transform.localRotation, transform.localScale);
        float widthMult = (transform.localScale.x + transform.localScale.y + transform.localScale.z) / 3;
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        foreach (var p in parts)
        {
            p.TransformBy(local, widthMult);
            if (p.MultipleSections)
                foreach (var s in p.ExtraSections) s.TransformBy(local, widthMult);
        }
        InvalidateDistances();
    }
    #endregion
}

/// <summary>
/// Hints stored in the low 16 bits of <see cref="VirtualRoadSection.flags"/>, shared by all projects.
/// The upper 16 bits are free for project/importer data.
/// </summary>
[Flags]
public enum VirtualRoadFlags
{
    None = 0,
    /// <summary>AI shouldn't choose this section.</summary>
    NoAI = 1 << 0,
    /// <summary>Loose surface (dirt, grass, gravel): AI should expect less grip.</summary>
    Offroad = 1 << 1,
    PitLane = 1 << 2,
    Shortcut = 1 << 3,
}

/// <summary>
/// One drivable cross-section strip: centre, direction, sideways axis and width.
/// A <see cref="VirtualRoadPart"/> is its main section; parallel paths at the same place are extra sections.
/// </summary>
[System.Serializable]
public class VirtualRoadSection
{
    public Vector3 position;

    /// <summary>Unit vector pointing to the right of the driving direction.</summary>
    public Vector3 side;

    public Vector3 forward;

    public float width;

    /// <summary>
    /// Bits 0-15: package meanings (<see cref="VirtualRoadFlags"/>).
    /// Bits 16-31: free for each project or importer (see <see cref="UserFlags"/>).
    /// </summary>
    public int flags;

    public const int UserShift = 16;

    public virtual float Width => width;

    public bool HasFlag(VirtualRoadFlags f) => (flags & (int)f) != 0;

    public void SetFlag(VirtualRoadFlags f, bool on)
    {
        if (on) flags |= (int)f; else flags &= ~(int)f;
    }

    /// <summary>The project-defined upper 16 bits.</summary>
    public int UserFlags
    {
        get => (int)((uint)flags >> UserShift);
        set => flags = (flags & 0xFFFF) | (value << UserShift);
    }

    public VirtualRoadSection()
    {

    }

    public VirtualRoadSection(Vector3 position)
    {
        this.position = position;
    }

    public Vector3 Right => position + side * width / 2;
    public Vector3 Left => position - side * width / 2;

    /// <summary>Signed distance of a point from the centre along <see cref="side"/> (positive = right).</summary>
    public float Lateral(Vector3 posInVroadLocalSpace) => Vector3.Dot(posInVroadLocalSpace - position, side);

    public void CopyFrom(VirtualRoadSection sourcePart, Transform sourceTransform, Transform myTransform)
    {
        position = myTransform.InverseTransformPoint(sourceTransform.TransformPoint(sourcePart.position));
        side = myTransform.InverseTransformDirection(sourceTransform.TransformDirection(sourcePart.side));
        forward = myTransform.InverseTransformDirection(sourceTransform.TransformDirection(sourcePart.forward));
        width = myTransform.InverseTransformVector(sourceTransform.TransformVector(sourcePart.side * sourcePart.width)).magnitude;
        flags = sourcePart.flags;
    }

    public void TransformBy(Matrix4x4 m, float widthMult)
    {
        position = m.MultiplyPoint3x4(position);
        side = m.MultiplyVector(side).normalized;
        forward = m.MultiplyVector(forward).normalized;
        width *= widthMult;
    }
}

[System.Serializable]
public class VirtualRoadPart : VirtualRoadSection
{
    // Separate type (not VirtualRoadPart[]) so Unity can serialize it: a class can't contain arrays of itself.
    [SerializeField]
    VirtualRoadSection[] extraSections = null;

    /// <summary>Parallel paths at this point (divided road, split around an obstacle), besides the main section.</summary>
    public VirtualRoadSection[] ExtraSections { get => extraSections; set => extraSections = value; }

    public int SectionsCount => (MultipleSections ? extraSections.Length : 0) + 1;

    public bool MultipleSections => extraSections != null && extraSections.Length > 0;

    public VirtualRoadPart()
    {

    }

    public VirtualRoadPart(Vector3 position) : base(position)
    {
    }

    public void FromAnotherTransform(VirtualRoadPart sourcePart, Transform sourceTransform, Transform myTransform)
    {
        CopyFrom(sourcePart, sourceTransform, myTransform);
        if (sourcePart.MultipleSections)
        {
            extraSections = new VirtualRoadSection[sourcePart.extraSections.Length];
            for (int i = 0; i < extraSections.Length; i++)
            {
                extraSections[i] = new VirtualRoadSection();
                extraSections[i].CopyFrom(sourcePart.extraSections[i], sourceTransform, myTransform);
            }
        }
        else extraSections = null;
    }

    /// <summary>Section index (0 = main) whose strip is closest to the point sideways.</summary>
    public int FindSection(Vector3 posInVroadLocalSpace)
    {
        int res = 0;
        if (MultipleSections)
        {
            float dist = SideDistance(this, posInVroadLocalSpace);
            for (int i = 0; i < extraSections.Length; i++)
            {
                float dist2 = SideDistance(extraSections[i], posInVroadLocalSpace);
                if (dist2 < dist)
                {
                    dist = dist2;
                    res = i + 1;
                }
            }
        }
        return res;
    }

    // 0 inside the strip, otherwise distance to its nearer edge; falls back to plain distance without a side axis
    static float SideDistance(VirtualRoadSection s, Vector3 p)
    {
        if (s.side.sqrMagnitude < 0.5f) return Vector3.Distance(s.position, p);
        return Mathf.Max(0, Mathf.Abs(s.Lateral(p)) - s.width / 2);
    }

    public VirtualRoadSection GetSection(int section)
    {
        if (section > 0 && extraSections != null && section - 1 < extraSections.Length)
        {
            return extraSections[section - 1];
        }
        return this;
    }

    public Vector3 GetPosition(int section = 0)
    {
        return GetSection(section).position;
    }
}

public enum VirtualRoadMarksMode
{
    Steps, // Follow the route
    Roads, // Virtual road is composed from other virtual roads
    Checkpoints // Reach the point, route no matters
}