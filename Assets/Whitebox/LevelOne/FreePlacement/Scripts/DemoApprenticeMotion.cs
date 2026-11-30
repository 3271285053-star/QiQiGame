using System.Collections.Generic;
using UnityEngine;

namespace QiQiGame.Whitebox
{
    [DisallowMultipleComponent]
    public sealed class DemoApprenticeMotion : MonoBehaviour
    {
        // The apprentice mesh was authored in a three-quarter stance, facing +X/-Z.
        private static readonly Vector3 ModelForward = new Vector3(1f, 0f, -.38f).normalized;
        private const float WalkSpeed = 3.1f;
        private const float StrideLength = 1.55f;
        private readonly List<Part> parts = new List<Part>();
        private Transform actor;
        private Camera sceneCamera;
        private FreePlacementPreview layout;
        private float phase;
        private bool posing;

        public void Configure(Transform actor, Camera camera, FreePlacementPreview layout)
        {
            ReleaseMeshes();
            this.actor = actor;
            sceneCamera = camera;
            this.layout = layout;
            if (!actor) return;
            foreach (var filter in actor.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh && filter.sharedMesh.isReadable)
                    parts.Add(new Part(filter));
            }
        }

        public void Move(Vector2 input, float dt)
        {
            if (!actor || !layout || !sceneCamera || dt <= 0f) return;
            input = Vector2.ClampMagnitude(input, 1f);
            if (input.sqrMagnitude < .0001f) { ResetPose(); return; }

            Vector3 right = Vector3.ProjectOnPlane(sceneCamera.transform.right, Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            Vector3 heading = right * input.x + forward * input.y;
            float yaw = Vector3.SignedAngle(ModelForward, heading, Vector3.up);
            Quaternion previous = actor.rotation;
            actor.rotation = Quaternion.RotateTowards(previous, Quaternion.Euler(0f, yaw, 0f), 720f * dt);

            Vector3 step = heading * (WalkSpeed * dt);
            if (!layout.TryMove(actor, actor.position + step))
            {
                actor.rotation = previous;
                ResetPose();
                return;
            }

            phase = Mathf.Repeat(phase + step.magnitude * (2f * Mathf.PI / StrideLength), 2f * Mathf.PI);
            float reach = 1f - Mathf.Cos(phase);
            float lift = Mathf.Sin(phase);
            float bounce = lift * lift * .026f;
            foreach (var part in parts) part.Pose(reach, lift, bounce);
            posing = true;
        }

        public void ResetPose()
        {
            if (posing)
                foreach (var part in parts) part.Rest();
            posing = false;
            phase = 0f;
        }

        private void OnDisable() => ResetPose();
        private void OnDestroy() => ReleaseMeshes();

        private void ReleaseMeshes()
        {
            ResetPose();
            foreach (var part in parts) part.Release();
            parts.Clear();
        }

        // Material batches combine limbs with shoes or sleeves. Bind light vertex
        // weights once, leaving the shared visual assets untouched during play.
        private sealed class Part
        {
            private readonly MeshFilter filter;
            private readonly Mesh original;
            private readonly Mesh animated;
            private readonly Vector3[] rest;
            private readonly Vector3[] posed;
            private readonly float[] swing;
            private readonly float[] stepSide;
            private readonly float[] torso;

            public Part(MeshFilter filter)
            {
                this.filter = filter;
                original = filter.sharedMesh;
                animated = Instantiate(original);
                animated.name = original.name + " (walking)";
                animated.MarkDynamic();
                filter.sharedMesh = animated;
                rest = original.vertices;
                posed = new Vector3[rest.Length];
                swing = new float[rest.Length];
                stepSide = new float[rest.Length];
                torso = new float[rest.Length];
                string materialBatch = filter.name;
                bool hasLegs = materialBatch == "Apprentice_Hair" || materialBatch == "Apprentice_Ink"
                    || materialBatch == "Apprentice_Cloth";
                bool hasArms = materialBatch == "Apprentice_Skin" || materialBatch == "Apprentice_Cloth";
                for (int i = 0; i < rest.Length; i++)
                {
                    Vector3 v = rest[i];
                    float side = Mathf.Clamp(v.z / .07f, -1f, 1f);
                    float leg = hasLegs ? Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.14f, .75f, v.y)) : 0f;
                    float arm = hasArms && v.y > .64f && Mathf.Abs(v.z) > .095f
                        ? Mathf.InverseLerp(1.24f, .74f, v.y) : 0f;
                    swing[i] = side * (.235f * leg - .17f * arm);
                    stepSide[i] = side * leg;
                    torso[i] = Mathf.InverseLerp(.14f, .80f, v.y);
                }
            }

            public void Pose(float reach, float lift, float bounce)
            {
                for (int i = 0; i < rest.Length; i++)
                {
                    Vector3 v = rest[i] + ModelForward * (swing[i] * reach);
                    v.y += Mathf.Max(0f, stepSide[i] * lift) * .115f + torso[i] * bounce;
                    posed[i] = v;
                }
                animated.vertices = posed;
                animated.RecalculateNormals();
                animated.RecalculateBounds();
            }

            public void Rest()
            {
                animated.vertices = rest;
                animated.RecalculateNormals();
                animated.bounds = original.bounds;
            }

            public void Release()
            {
                if (filter && filter.sharedMesh == animated) filter.sharedMesh = original;
                if (animated) Destroy(animated);
            }
        }
    }
}
