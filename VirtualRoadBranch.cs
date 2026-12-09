using System;
using UnityEngine;

public enum VirtualRoadBranchType
{
	Default = 0,
	Start = 1,
	Finish = 2,
	Shortcut = 3,
	PitLane = 4,
	AlternativeLane = 5,
    Logic = 6
}

public class VirtualRoadBranch : MonoBehaviour
{
    public VirtualRoadBranchType type;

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
        if (parts != null)
        {
            for (int i = 0; i < (Looped ? parts.Length : parts.Length - 1); i++)
            {
                var p1 = transform.TransformPoint(GetPart(i).position);
                var p2 = transform.TransformPoint(GetPart(i + 1).position);
                dist += Vector3.Distance(p1, p2);
            }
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