using System;
using UnityEngine;

/// <summary>
/// Meanings stored in the low 16 bits of <see cref="VirtualRoadBranchSettings.flags"/>, shared by all projects.
/// The upper 16 bits are free for project/importer data.
/// </summary>
[Flags]
public enum VirtualRoadBranchFlags
{
	None = 0,
	/// <summary>Lead-in driven once before the first lap, from the grid to the route. Cars start on it.</summary>
	Start = 1 << 0,
	/// <summary>Run-out after the finish.</summary>
	Finish = 1 << 1,
	/// <summary>Shorter than the main route between its ends.</summary>
	Shortcut = 1 << 2,
	PitLane = 1 << 3,
	Alternative = 1 << 4
}

public class VirtualRoadBranch : MonoBehaviour
{
	/// <summary>Bits 0-15: <see cref="VirtualRoadBranchFlags"/>.</summary>
	public int flags;

    #region Parts

    [SerializeField]
    public VirtualRoadPart[] parts = null;

    public VirtualRoadPart GetPart(int i)
    {
        if (parts.Length == 0) return null;
        while (i < 0)
            i += parts.Length;
        return parts[i % parts.Length];
    }

    #endregion

    public bool HasFlag(VirtualRoadBranchFlags f) => (flags & (int)f) != 0;

	public void SetFlag(VirtualRoadBranchFlags f, bool on)
	{
		if (on) flags |= (int)f; else flags &= ~(int)f;
	}

	public void CopySettingsFrom(VirtualRoadBranch s)
	{
		name = s.name;
		flags = s.flags;
	}

	/// <summary>For driving the branch the other way: ends swap, Start and Finish swap.</summary>
	public void SwapEnds()
	{
		bool start = HasFlag(VirtualRoadBranchFlags.Start), finish = HasFlag(VirtualRoadBranchFlags.Finish);
		SetFlag(VirtualRoadBranchFlags.Start, finish);
		SetFlag(VirtualRoadBranchFlags.Finish, start);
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

    public virtual float CalcRoadDistance()
    {
        float dist = 0;
        for (int i = 0; i < (Looped ? parts.Length : parts.Length - 1); i++)
        {
            var p1 = transform.TransformPoint(GetPart(i).position);
            var p2 = transform.TransformPoint(GetPart(i + 1).position);
            dist += Vector3.Distance(p1, p2);
        }
        return dist;
    }

    public virtual bool Looped => false;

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
        for (int i = 0; i < (Looped ? parts.Length : parts.Length - 1); i++)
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
        }
        Gizmos.matrix = Matrix4x4.identity;

        GL.End();
        GL.PopMatrix();
    }
#endif
}