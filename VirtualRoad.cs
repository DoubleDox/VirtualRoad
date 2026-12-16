using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class VirtualRoad : VirtualRoadBranch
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
    private VirtualRoadBranch[] branches;

    public VirtualRoadBranch[] Branches => branches;

    [SerializeField]
    [Tooltip("true for circuit tracks")]
    protected bool looped = true;

    public override bool Looped => looped;

    [SerializeField]
    [Tooltip("If track allows traffic")]
    [Obsolete("Possibly unused")]
    protected bool traffic = true;

    //public bool Traffic => traffic;

    [SerializeField]
    private VirtualRoadMarksMode marksMode = VirtualRoadMarksMode.Steps;
    public VirtualRoadMarksMode MarksMode { get { return marksMode; } set { marksMode = value; } }

    [SerializeField]
    protected bool isSub = false; // possibly is currently driven by separation of branches/main road

    [SerializeField]
    protected bool hasStartPoint = false;
    public bool HasStartPoint { get => hasStartPoint; set => hasStartPoint = value; }

    [SerializeField]
    protected Vector3 startPoint;

    public Vector3 StartPoint { get => startPoint; set => startPoint = value; }

    [SerializeField]
    protected Pose[] startGrid;

    public Pose[] StartGrid { get => startGrid; set => startGrid = value; }

    #region Runtime
    float[] distances = null; // Length of distances = Length of parts

    List<int> branchStarts = new List<int>();
    #endregion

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

        if (branches != null && System.Array.Find(branches, b => b.type == VirtualRoadBranchType.Default) != null)
        {
            BuildFromBranches();
        }
        else
            branchStarts.Add(0);
    }

    protected virtual void OnDestroy()
    {
        if (!isSub)
        {
            roads.Remove(this);
            OnVirtualRoadDestroyed?.Invoke(this);
        }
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

        for (int i = 0; i < branchStarts.Count; i++)
            branchStarts[i] = parts.Length - branchStarts[i];
        branchStarts.Reverse();
    }

    [ContextMenu("Build from branches")]
    void BuildFromBranches()
    {
        List<VirtualRoadPart> parts = new List<VirtualRoadPart>();
        var main = System.Array.FindAll(branches, b => b.type == VirtualRoadBranchType.Default);
        for (int i = 0; i < main.Length; i++)
        {
            if (Application.isPlaying)
                branchStarts.Add(parts.Count);
            bool reverse = false;

            if (i > 0 && parts.Count > 0)
            {
                var last = parts[parts.Count - 1].position;
                if (Vector3.Distance(last, main[i].parts[0].position) >
                    Vector3.Distance(last, main[i].parts[main[i].parts.Length - 1].position))
                {
                    reverse = true;
                }
            }
            else if (i == 0 && main.Length > 1)
            {
                float s0s1 = Vector3.Distance(main[0].parts[0].position, main[1].parts[0].position);
                float s0f1 = Vector3.Distance(main[0].parts[0].position, main[1].parts[main[1].parts.Length - 1].position);
                float f0s1 = Vector3.Distance(main[0].parts[main[0].parts.Length - 1].position, main[1].parts[0].position);
                float f0f1 = Vector3.Distance(main[0].parts[main[0].parts.Length - 1].position, main[1].parts[main[1].parts.Length - 1].position);
                if (s0s1 + s0f1 < f0s1 + f0f1) // add 1 meter diff to prevent reversing on two cycling Branches
                    reverse = true;
            }

            for (int k = 0; k < main[i].parts.Length; k++)
            {
                var pos = main[i].parts[reverse ? main[i].parts.Length - k - 1 : k];
                var newPos = new VirtualRoadPart();
                newPos.FromAnotherTransform(pos, main[i].transform, transform);
                parts.Add(newPos);
            }
        }
        if (!looped && Application.isPlaying)
            branchStarts.Add(parts.Count - 1);
        this.parts = parts.ToArray();
    }

    public int GetNextBranchStart(int current)
    {
        int min = 0;
        for (int i = 1; i < branchStarts.Count; i++)
        {
            if (Mathf.Min(Mathf.Abs(branchStarts[i] - current), Mathf.Abs(branchStarts[i] + parts.Length - current)) <
                Mathf.Min(Mathf.Abs(branchStarts[min] - current), Mathf.Abs(branchStarts[min] + parts.Length - current)))
                min = i;
        }
        return min;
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

    public override Bounds GetBounds()
    {
        Bounds b = base.GetBounds();
        foreach (var vroad in branches)
        {
            var vrb = vroad.GetBounds();
            if (vrb.size.sqrMagnitude > 0)
            {
                if (b.size.sqrMagnitude > 0)
                    b.Encapsulate(vrb);
                else
                    b = vrb;
            }
        }
        return b;
    }

    public override float CalcRoadDistance()
    {
        var dist = base.CalcRoadDistance();

        if (branches != null && branches.Length > 0)
        {
            foreach (var f in branches)
                if (f.type == VirtualRoadBranchType.Default)
                    dist += f.CalcRoadDistance();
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

    public VirtualRoadBranch CreateBranch(VirtualRoadBranchType type = VirtualRoadBranchType.Default)
    {
        var inst = new GameObject();
        // identity local transform: branch parts are given in this road's local space
        inst.transform.SetParent(transform, false);
        inst.name = "branch_" + type;
        var vrb = inst.AddComponent<VirtualRoadBranch>();
        vrb.type = type;

        if (branches == null)
            branches = new VirtualRoadBranch[1];
        else
            System.Array.Resize(ref branches, branches.Length + 1);
        
        branches[^1] = vrb;

        return vrb;
    }
    #endregion
}

public enum VirtualRoadMarksMode
{
    Steps, // Follow the route
    Roads, // Virtual road is composed from other virtual roads
    Checkpoints // Reach the point, route no matters
}