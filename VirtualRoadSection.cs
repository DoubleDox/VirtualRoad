using System;
using UnityEngine;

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
	/// Hard limits (walls, barriers, end of the usable area) measured from <see cref="position"/> along
	/// -<see cref="side"/> (left) and +<see cref="side"/> (right). Usually at or beyond the strip edges (width / 2):
	/// the room in between is a shoulder a car can use but AI shouldn't aim for. 0 = unknown.
	/// </summary>
	public float wallLeft, wallRight;

	public bool HasWalls => wallLeft > 0 || wallRight > 0;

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

	/// <summary>Wall positions; the strip edges when the wall is unknown.</summary>
	public Vector3 RightWall => position + side * (wallRight > 0 ? wallRight : width / 2);
	public Vector3 LeftWall => position - side * (wallLeft > 0 ? wallLeft : width / 2);

	/// <summary>Signed distance of a point from the centre along <see cref="side"/> (positive = right).</summary>
	public float Lateral(Vector3 posInVroadLocalSpace) => Vector3.Dot(posInVroadLocalSpace - position, side);

	public void CopyFrom(VirtualRoadSection sourcePart, Transform sourceTransform, Transform myTransform)
	{
		position = myTransform.InverseTransformPoint(sourceTransform.TransformPoint(sourcePart.position));
		side = myTransform.InverseTransformDirection(sourceTransform.TransformDirection(sourcePart.side));
		forward = myTransform.InverseTransformDirection(sourceTransform.TransformDirection(sourcePart.forward));
		width = myTransform.InverseTransformVector(sourceTransform.TransformVector(sourcePart.side * sourcePart.width)).magnitude;
		wallLeft = myTransform.InverseTransformVector(sourceTransform.TransformVector(sourcePart.side * sourcePart.wallLeft)).magnitude;
		wallRight = myTransform.InverseTransformVector(sourceTransform.TransformVector(sourcePart.side * sourcePart.wallRight)).magnitude;
		flags = sourcePart.flags;
	}

	public void TransformBy(Matrix4x4 m, float widthMult)
	{
		position = m.MultiplyPoint3x4(position);
		side = m.MultiplyVector(side).normalized;
		forward = m.MultiplyVector(forward).normalized;
		width *= widthMult;
		wallLeft *= widthMult;
		wallRight *= widthMult;
	}
}