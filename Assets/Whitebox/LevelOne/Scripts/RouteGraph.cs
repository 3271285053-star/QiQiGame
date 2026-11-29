using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class RouteGraph : MonoBehaviour
{
    public Transform spawn;
    public Transform[] mainNodes = Array.Empty<Transform>();
    public Transform core;
    [Min(0.01f)] public float laneWidth = 1.8f;

    // Returns world-space points including each anchor once. Incomplete routes
    // stay empty so an inspector preview cannot accidentally bridge a missing node.
    public Vector3[] Sample(int samplesPerSegment)
    {
        if (!spawn || !core || mainNodes == null)
            return Array.Empty<Vector3>();

        var anchors = new Vector3[mainNodes.Length + 2];
        anchors[0] = spawn.position;
        for (int i = 0; i < mainNodes.Length; i++)
        {
            if (!mainNodes[i])
                return Array.Empty<Vector3>();
            anchors[i + 1] = mainNodes[i].position;
        }
        anchors[anchors.Length - 1] = core.position;

        int steps = Mathf.Max(1, samplesPerSegment);
        var sampled = new Vector3[(anchors.Length - 1) * steps + 1];
        Vector3 incoming = anchors[1] - anchors[0];
        for (int i = 0; i < anchors.Length - 1; i++)
        {
            Vector3 a = anchors[i];
            Vector3 b = anchors[i + 1];
            Vector3 outgoing = b - a;
            if (i + 2 < anchors.Length)
                outgoing = LimitedTangent(b - a, anchors[i + 2] - b);

            // Catmull-Rom endpoint tangents expressed as Bezier handles.
            Vector3 firstHandle = a + incoming / 3f;
            Vector3 lastHandle = b - outgoing / 3f;
            for (int k = 0; k < steps; k++)
            {
                float t = (float)k / steps;
                float u = 1f - t;
                sampled[i * steps + k] = u * u * u * a + 3f * u * u * t * firstHandle
                    + 3f * u * t * t * lastHandle + t * t * t * b;
            }
            incoming = outgoing;
        }
        sampled[sampled.Length - 1] = anchors[anchors.Length - 1];
        return sampled;
    }

    private static Vector3 LimitedTangent(Vector3 before, Vector3 after)
    {
        return new Vector3(Slope(before.x, after.x), Slope(before.y, after.y), Slope(before.z, after.z));
    }

    private static float Slope(float before, float after)
    {
        if (before * after <= 0f)
            return 0f;

        // Keep the handles inside their own spans. In particular the single
        // low point of the approach stays at Path_Bend with no extra dip.
        float average = (before + after) * 0.5f;
        float limit = 1.5f * Mathf.Min(Mathf.Abs(before), Mathf.Abs(after));
        return Mathf.Clamp(average, -limit, limit);
    }
}
