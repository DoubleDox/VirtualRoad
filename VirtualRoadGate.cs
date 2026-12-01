using System;
using UnityEngine;

/// <summary>
/// Meanings stored in the low 16 bits of <see cref="VirtualRoadGate.flags"/>, shared by all projects.
/// The upper 16 bits are free for project/importer data.
/// </summary>
[Flags]
public enum VirtualRoadGateFlags
{
	None = 0,
	/// <summary>Lap is counted when this gate is passed.</summary>
	StartFinish = 1 << 0,
	/// <summary>Split time / time bonus point.</summary>
	Timed = 1 << 1,
	/// <summary>Doesn't have to be passed for the lap to count.</summary>
	Optional = 1 << 2,
}

/// <summary>
/// A gate on a <see cref="VirtualRoad"/>: a line across the track and/or a circle a car has to enter.
/// Gates are an independent layer next to the parts: in <see cref="VirtualRoadMarksMode.Steps"/> they are extras
/// (lap line, splits), in <see cref="VirtualRoadMarksMode.Checkpoints"/> the gates in array order are the course.
/// All positions are in the VirtualRoad's local space.
/// </summary>
[Serializable]
public class VirtualRoadGate
{
	/// <summary>Centre of the gate line.</summary>
	public Vector3 position;

	/// <summary>Passing direction (unit vector).</summary>
	public Vector3 forward;

	/// <summary>Length of the gate line across <see cref="forward"/>, centred on <see cref="position"/>. 0 = no line.</summary>
	public float width;

	/// <summary>
	/// &gt; 0: the gate also counts when a car enters a circle (measured in xz) of this radius, centred
	/// <see cref="radius"/> ahead of the line (<see cref="CircleCenter"/>), i.e. touching the line from the front.
	/// </summary>
	public float radius;

	/// <summary>Vertical tolerance around <see cref="position"/> (keeps a gate under a bridge from firing for cars on it). 0 = unlimited.</summary>
	public float height;

	/// <summary>Bits 0-15: <see cref="VirtualRoadGateFlags"/>. Bits 16-31: free for each project or importer.</summary>
	public int flags;

	/// <summary>Nearest route part (<see cref="VirtualRoad.parts"/>), -1 when the road has no parts.</summary>
	public int part = -1;

	public const int UserShift = 16;

	public bool HasFlag(VirtualRoadGateFlags f) => (flags & (int)f) != 0;

	public void SetFlag(VirtualRoadGateFlags f, bool on)
	{
		if (on) flags |= (int)f; else flags &= ~(int)f;
	}

	/// <summary>The project-defined upper 16 bits.</summary>
	public int UserFlags
	{
		get => (int)((uint)flags >> UserShift);
		set => flags = (flags & 0xFFFF) | (value << UserShift);
	}

	/// <summary>Unit vector along the gate line, to the right of <see cref="forward"/>.</summary>
	public Vector3 Side => Vector3.Cross(Vector3.up, forward).normalized;

	public Vector3 CircleCenter => position + forward * radius;

	public Vector3 Left => position - Side * width / 2;
	public Vector3 Right => position + Side * width / 2;

	/// <summary>
	/// True if moving from <paramref name="from"/> to <paramref name="to"/> (VirtualRoad local space) passes the gate:
	/// crosses the line in the forward direction within its width, or enters the circle.
	/// Call it with a car's previous and current position every frame.
	/// </summary>
	public bool Passed(Vector3 from, Vector3 to)
	{
		if (height > 0 && Mathf.Abs(to.y - position.y) > height && Mathf.Abs(from.y - position.y) > height)
			return false;

		if (width > 0)
		{
			float a = Vector3.Dot(from - position, forward), b = Vector3.Dot(to - position, forward);
			if (a < 0 && b >= 0)
			{
				var p = Vector3.Lerp(from, to, a / (a - b));
				if (Mathf.Abs(Vector3.Dot(p - position, Side)) <= width / 2) return true;
			}
		}

		if (radius > 0)
		{
			var c = CircleCenter;
			var p0 = new Vector2(from.x - c.x, from.z - c.z);
			var p1 = new Vector2(to.x - c.x, to.z - c.z);
			if (p0.sqrMagnitude > radius * radius)
			{
				// closest point of the move to the centre, so a fast car can't jump through the circle
				var d = p1 - p0;
				float t = d.sqrMagnitude > 0 ? Mathf.Clamp01(-Vector2.Dot(p0, d) / d.sqrMagnitude) : 0;
				if ((p0 + d * t).sqrMagnitude <= radius * radius) return true;
			}
		}
		return false;
	}

	public void TransformBy(Matrix4x4 m, float widthMult)
	{
		position = m.MultiplyPoint3x4(position);
		forward = m.MultiplyVector(forward).normalized;
		width *= widthMult;
		radius *= widthMult;
		height *= widthMult;
	}
}
