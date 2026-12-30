using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[RequireComponent(typeof(VirtualRoad))]
public class VirtualRoadMissionHolder : MonoBehaviour
#if UNITY_SHARED
    , IMissionHolder
#endif
{
    [SerializeField]
    private int internalId;

    public bool IsEnabled => true;

    public int InternalID => internalId;

    [SerializeField]
    private string[] props;

    public string[] Props => props;

    public void StoreProps(Dictionary<string, string> props)
    {
        var vroad = GetComponent<VirtualRoad>();

        props.Add("length", Mathf.RoundToInt(vroad.CalcRoadDistance()).ToString());
        props.Add("looped", vroad.Looped ? "1" : "0");
        //if (traffic)
            //props.Add("traffic", "1");
        foreach (var prop in this.props)
            if (!props.ContainsKey(prop))
                props.Add(prop, "1");

        var total = vroad.parts.Length * 4;
        foreach (var sr in vroad.Branches)
            total += sr.parts.Length * 4;
        var ms = new MemoryStream(24 + total);
        BinaryWriter bw = new BinaryWriter(ms);
        var b = vroad.GetBounds();
        if (b.size.sqrMagnitude < 1e-5) Debug.LogError("VRoad has no bounds!");
        bw.Write(b.min.x);
        bw.Write(b.min.y);
        bw.Write(b.min.z);
        bw.Write(b.max.x);
        bw.Write(b.max.y);
        bw.Write(b.max.z);

        foreach (var road in vroad.Branches)
        {
            foreach (var p in road.parts)
                WritePartRelative(bw, b, p);
        }

        foreach (var p in vroad.parts)
            WritePartRelative(bw, b, p);

        props.Add("virtualroad", Convert.ToBase64String(ms.GetBuffer()));
    }

    private void WritePartRelative(BinaryWriter bw, Bounds b, VirtualRoadPart vrp)
    {
        var rel = vrp.position - b.min;
        rel.Scale(new Vector3(255 / (b.max.x - b.min.x), 255 / (b.max.y - b.min.y), 255 / (b.max.z - b.min.z)));
        bw.Write((byte)rel.x);
        bw.Write((byte)rel.y);
        bw.Write((byte)rel.z);
        bw.Write((byte)Mathf.Clamp01(vrp.width / 32));
    }
}
