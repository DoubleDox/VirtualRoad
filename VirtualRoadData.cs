using System;
using UnityEngine;

public class VirtualRoadData : MonoBehaviour
{
    [SerializeField]
    [Tooltip("true for circuit tracks")]
    protected bool looped = true;

    public bool Looped => looped;

    [SerializeField]
    [Tooltip("If track allows traffic")]
    [Obsolete("Possibly unused")]
    protected bool traffic = true;

    //public bool Traffic => traffic;

    public VirtualRoadPart[] parts = null;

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