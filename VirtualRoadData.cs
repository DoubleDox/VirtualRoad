using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class VirtualRoadData : MonoBehaviour
{
    protected static List<VirtualRoadData> roads = new List<VirtualRoadData>();

    public static List<VirtualRoadData> Roads => roads;

    public static int ActiveId = 0;
    public static VirtualRoadData GetVirtualRoad()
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

    public static event Action<VirtualRoadData> OnVirtualRoadCreated;

    public static event Action<VirtualRoadData> OnVirtualRoadDestroyed;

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

    public void Recalculate(bool withSide = true)
    {
        if (parts.Length < 2) return;
        for (int i = 0; i < parts.Length; i++)
        {
            parts[i].forward = (GetPart(i + 1).position - GetPart(i).position).normalized;
            if (withSide)
                parts[i].side = Vector3.Cross(Vector3.up, (parts[i].forward + GetPart(i - 1).forward).normalized);
        }
    }

    public void SetLooped(bool isLooped)
    {
        looped = isLooped;
    }

    public virtual void Reverse()
    {
        parts = parts.Reverse().ToArray();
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

    protected void CheckInitDistances()
    {
        if (distances == null)
        {
            distances = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                distances[i] = (i > 0 ? distances[i - 1] : 0) + Vector3.Distance(parts[i].position, parts[(i + 1) % parts.Length].position);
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
    public void ApplyTransform()
    {
        for (int i = 0; i < parts.Length; i++)
            parts[i].position = transform.TransformPoint(parts[i].position);

        float widthMult = (transform.localScale.x + transform.localScale.y + transform.localScale.z) / 3;
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        for (int i = 0; i < parts.Length; i++)
        {
            parts[i].position = transform.InverseTransformPoint(parts[i].position);
            parts[i].width *= widthMult;
        }
    }
    #endregion
}

[System.Serializable]
public class VirtualRoadPart
{
    // ??
    public byte minType = 0;

    public Vector3 position;

    public Vector3 side;

    public Vector3 forward;

    public float width;

    public virtual float Width => width;

    VirtualRoadPart[] extraSections = null;

    public VirtualRoadPart[] ExtraSections { get => extraSections; set => extraSections = value; }

    public int SectionsCount => (MultipleSections ? extraSections.Length : 0) + 1;

    public VirtualRoadPart()
    {

    }

    public VirtualRoadPart(Vector3 position)
    {
        this.position = position;
    }


    public void FromAnotherTransform(VirtualRoadPart sourcePart, Transform sourceTransform, Transform myTransform)
    {
        position = myTransform.InverseTransformPoint(sourceTransform.TransformPoint(sourcePart.position));
        side = myTransform.InverseTransformDirection(sourceTransform.TransformDirection(sourcePart.side));
        forward = myTransform.InverseTransformDirection(sourceTransform.TransformDirection(sourcePart.forward));
        width = myTransform.InverseTransformDirection(sourceTransform.TransformVector(sourcePart.side * sourcePart.width)).magnitude;
    }

    public int FindSection(Vector3 posInVroadLocalSpace)
    {
        int res = 0;
        if (MultipleSections)
        {
            float dist = Vector3.Distance(position, posInVroadLocalSpace);
            for (int i = 0; i < extraSections.Length; i++)
            {
                float dist2 = Vector3.Distance(position, extraSections[i].position);
                if (dist2 < dist)
                {
                    dist = dist2;
                    res = i + 1;
                }
            }
        }
        return res;
    }
    
    public VirtualRoadPart GetSection(int section)
    {
        if (section > 0 && extraSections != null && section < extraSections.Length)
        {
            return extraSections[section - 1];
        }
        return this;
    }

    public Vector3 GetPosition(int section = 0)
    {
        return GetSection(section).position;
    }

    public bool MultipleSections => extraSections != null && extraSections.Length > 0;

    public Vector3 Right => position + side * width / 2;
    public Vector3 Left => position - side * width / 2;
}

public enum VirtualRoadMarksMode
{
    Steps, // Follow the route
    Roads, // Virtual road is composed from other virtual roads
    Checkpoints // Reach the point, route no matters
}