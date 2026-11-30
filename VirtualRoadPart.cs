using System;
using UnityEngine;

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