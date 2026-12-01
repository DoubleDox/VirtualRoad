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

    [SerializeField]
    [Tooltip("Starting grid slots in this object's local space (forward = driving direction); slot 0 = pole")]
    protected Pose[] startGrid = null;

    /// <summary>Starting grid slots in this object's local space; slot 0 = pole. Null/empty if unknown.
    /// Not changed by <see cref="Reverse"/>: a reversed track has its own grid.</summary>
    public Pose[] StartGrid { get => startGrid; set => startGrid = value; }

    public bool HasStartGrid => startGrid != null && startGrid.Length > 0;

    /// <summary>World pose of a grid slot (clamped to the available slots).</summary>
    public Pose GetStartGridPose(int slot)
    {
        var g = startGrid[Mathf.Clamp(slot, 0, startGrid.Length - 1)];
        return new Pose(transform.TransformPoint(g.position), transform.rotation * g.rotation);
    }

    public VirtualRoadPart[] parts = null;

    /// <summary>
    /// Gates in passing order, independent of <see cref="parts"/>. With <see cref="VirtualRoadMarksMode.Steps"/> they
    /// are extras (lap line, splits); with <see cref="VirtualRoadMarksMode.Checkpoints"/> they are the course and
    /// <see cref="parts"/> may be empty. Local space.
    /// </summary>
    [Tooltip("Gates in passing order (lap line, splits, checkpoints); local space")]
    public VirtualRoadGate[] gates = null;

    public bool HasGates => gates != null && gates.Length > 0;

    public VirtualRoadGate GetGate(int i)
    {
        if (!HasGates) return null;
        i %= gates.Length;
        return gates[i < 0 ? i + gates.Length : i];
    }

    /// <summary>Index of the gate after <paramref name="i"/>; wraps on looped roads, stays on the last one otherwise.</summary>
    public int NextGate(int i)
    {
        if (!HasGates) return -1;
        return looped ? (i + 1) % gates.Length : Mathf.Min(i + 1, gates.Length - 1);
    }

    /// <summary>First gate with the given flag, -1 if none.</summary>
    public int FindGate(VirtualRoadGateFlags flag)
    {
        if (gates != null)
            for (int i = 0; i < gates.Length; i++)
                if (gates[i].HasFlag(flag)) return i;
        return -1;
    }

    /// <summary>Sets <see cref="VirtualRoadGate.part"/> to the nearest part (or -1 without parts).</summary>
    public void AssignGateParts()
    {
        if (gates == null) return;
        foreach (var g in gates)
        {
            g.part = -1;
            if (parts == null) continue;
            float best = float.MaxValue;
            for (int i = 0; i < parts.Length; i++)
            {
                float d = (parts[i].position - g.position).sqrMagnitude;
                if (d < best) { best = d; g.part = i; }
            }
        }
    }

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

    /// <summary>Reverses the driving direction (order, forward and side of every part and section, and the gates;
    /// a start/finish gate stays first).</summary>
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
        if (HasGates)
        {
            var reversed = gates.Reverse().ToArray();
            foreach (var g in reversed)
            {
                if (g.radius > 0) g.position += g.forward * (2 * g.radius); // keep the circle where it is
                g.forward = -g.forward;
            }
            int start = Array.FindIndex(reversed, g => g.HasFlag(VirtualRoadGateFlags.StartFinish));
            gates = start > 0 ? reversed.Skip(start).Concat(reversed.Take(start)).ToArray() : reversed;
            AssignGateParts();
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

#if UNITY_EDITOR
    // Hovered > 0 - selected point
    // Hovered < 0 - selected line
    public int Hovered { get; set; }

    private Material lineMaterial;

    private void CreateLineMaterial()
    {
        if (lineMaterial != null) return;
        Shader shader = Shader.Find("Hidden/Internal-Colored");
        lineMaterial = new Material(shader);
        lineMaterial.hideFlags = HideFlags.HideAndDontSave;
        lineMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        lineMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        lineMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        lineMaterial.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        lineMaterial.SetInt("_ZWrite", 0);
    }

    private void OnDrawGizmos()
    {
        if (parts == null) return;

        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && Hovered != 0)
        {
            UnityEditor.Selection.activeGameObject = gameObject;
        }

        if (!lineMaterial) CreateLineMaterial();
        GL.PushMatrix();
        lineMaterial.SetPass(0);
        GL.MultMatrix(transform.localToWorldMatrix);

        GL.Begin(GL.LINES);
        Gizmos.matrix = transform.localToWorldMatrix;

        var defColor =
            Array.IndexOf(UnityEditor.Selection.gameObjects, gameObject) >= 0 ? Color.yellow :
            Color.white;
        for (int i = 0; i < (looped ? parts.Length : parts.Length - 1); i++)
        {
            GL.Color(Hovered < 0 && -Hovered == i + 1 ? Color.red : defColor);
            GL.Vertex(parts[i].position);
            GL.Vertex(GetPart(i + 1).position);

            GL.Color(Hovered > 0 && Hovered == i + 1 ? Color.red : defColor);
            Gizmos.DrawSphere(parts[i].position, 0.5f / transform.lossyScale.magnitude);

            if (parts[i].MultipleSections)
            {
                GL.Color(Color.purple);
                for (int k = 0; k < parts[i].ExtraSections.Length; k++)
                {
                    var ch = parts[i].ExtraSections[k];
                    GL.Vertex(ch.position - ch.side * ch.width / 2);
                    GL.Vertex(ch.position + ch.side * ch.width / 2);
                }
            }
            GL.Color(Color.white);
            if (parts[i].width > 0)
            {
                GL.Vertex(parts[i].position - parts[i].side * parts[i].width / 2);
                GL.Vertex(parts[i].position + parts[i].side * parts[i].width / 2);
            }
            if (parts[i].HasWalls)
            {
                // shoulders: strip edge -> wall
                GL.Color(new Color(1f, 0.5f, 0f));
                GL.Vertex(parts[i].Left);
                GL.Vertex(parts[i].LeftWall);
                GL.Vertex(parts[i].Right);
                GL.Vertex(parts[i].RightWall);
            }
        }
        if (HasStartGrid)
        {
            GL.Color(Color.green);
            foreach (var g in startGrid)
            {
                Vector3 f = g.rotation * Vector3.forward, r = g.rotation * Vector3.right;
                GL.Vertex(g.position - r);
                GL.Vertex(g.position + r);
                GL.Vertex(g.position);
                GL.Vertex(g.position + f * 2);
            }
        }
        if (HasGates)
        {
            foreach (var g in gates)
            {
                var col = g.HasFlag(VirtualRoadGateFlags.StartFinish) ? Color.red :
                          g.HasFlag(VirtualRoadGateFlags.Optional) ? Color.gray : Color.cyan;
                GL.Color(col);
                if (g.width > 0)
                {
                    GL.Vertex(g.Left);
                    GL.Vertex(g.Right);
                    GL.Vertex(g.position);
                    GL.Vertex(g.position + g.forward * Mathf.Max(g.width * 0.15f, 1f));
                }
                if (g.radius > 0)
                {
                    GL.Color(new Color(col.r, col.g, col.b, 0.35f));
                    var c = g.CircleCenter;
                    const int seg = 32;
                    for (int k = 0; k < seg; k++)
                    {
                        float a0 = k * Mathf.PI * 2 / seg, a1 = (k + 1) * Mathf.PI * 2 / seg;
                        GL.Vertex(c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * g.radius);
                        GL.Vertex(c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * g.radius);
                    }
                }
            }
        }
        Gizmos.matrix = Matrix4x4.identity;

        GL.End();
        GL.PopMatrix();
    }
#endif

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
    /// <summary>Bakes this object's local position/rotation/scale into the parts, start point, start grid and gates,
    /// and resets the local transform.</summary>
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
        startPoint = local.MultiplyPoint3x4(startPoint);
        if (gates != null)
            foreach (var g in gates) g.TransformBy(local, widthMult);
        if (startGrid != null)
            for (int i = 0; i < startGrid.Length; i++)
                startGrid[i] = new Pose(local.MultiplyPoint3x4(startGrid[i].position), local.rotation * startGrid[i].rotation);
        InvalidateDistances();
    }
    #endregion
}

public enum VirtualRoadMarksMode
{
    Steps, // Follow the route
    Roads, // Virtual road is composed from other virtual roads
    Checkpoints // Reach the point, route no matters
}