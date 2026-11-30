using System;
using System.Collections.Generic;
using UnityEngine;

namespace QiQiGame.Whitebox
{
    [DisallowMultipleComponent]
    public sealed class DemoButterfly : MonoBehaviour
    {
        private enum Motion { Flight, Windup, Recovery, Stunned }

        private const float Reach = 1.18f;
        private const float WindupSeconds = .78f;
        private const float RecoverySeconds = .64f;
        private static Mesh wingMesh;
        private static Mesh bodyMesh;
        private static int meshUsers;

        private Transform core;
        private Transform[] structures;
        private bool[] visited;
        private Transform attackTarget;
        private Action<DemoButterfly> defeated;
        private Action<Transform, int> strike;
        private Transform thorax;
        private Transform leftWing;
        private Transform rightWing;
        private bool holdsMeshes;
        private int health;
        private float moveSpeed;
        private float flutter;
        private float remaining;
        private Motion motion;

        public bool Alive => health > 0;
        public bool IsWindingUp => Alive && motion == Motion.Windup;
        public Vector3 Velocity { get; private set; }
        public Vector3 AimPoint => thorax ? thorax.position : transform.position + Vector3.up * .6f;

        public void Initialize(Transform goal, Transform[] towers, int hp, float speed,
            Material wingMaterial, Material bodyMaterial, Action<DemoButterfly> onDeath, Action<Transform, int> onStrike)
        {
            core = goal;
            structures = towers ?? Array.Empty<Transform>();
            visited = new bool[structures.Length];
            health = Mathf.Max(1, hp);
            moveSpeed = Mathf.Max(0f, speed);
            defeated = onDeath;
            strike = onStrike;
            attackTarget = null;
            motion = Motion.Flight;
            remaining = 0f;
            Velocity = Vector3.zero;
            flutter = Mathf.Repeat(transform.position.z * 2.3f, Mathf.PI * 2f);

            if (!thorax)
            {
                AcquireMeshes();
                thorax = MakePart("Thorax", transform, bodyMesh, bodyMaterial);
                leftWing = MakePart("LeftWing", thorax, wingMesh, wingMaterial);
                rightWing = MakePart("RightWing", thorax, wingMesh, wingMaterial);
                leftWing.localScale = new Vector3(-1f, 1f, 1f);
                leftWing.localPosition = new Vector3(-.045f, .04f, 0f);
                rightWing.localPosition = new Vector3(.045f, .04f, 0f);
            }
            else
            {
                thorax.GetComponent<MeshRenderer>().sharedMaterial = bodyMaterial;
                leftWing.GetComponent<MeshRenderer>().sharedMaterial = wingMaterial;
                rightWing.GetComponent<MeshRenderer>().sharedMaterial = wingMaterial;
            }

            if (core) Face(core.position);
            Pose();
        }

        public void Tick(float dt)
        {
            if (!Alive || dt <= 0f) return;
            Velocity = Vector3.zero;
            flutter = Mathf.Repeat(flutter + dt * 21f, Mathf.PI * 2f);
            switch (motion)
            {
                case Motion.Flight:
                    Advance(dt);
                    break;
                case Motion.Windup:
                    if (!InReach(attackTarget))
                    {
                        motion = Motion.Flight;
                        attackTarget = null;
                        break;
                    }
                    Face(attackTarget.position);
                    remaining -= dt;
                    if (remaining <= 0f)
                    {
                        var hit = attackTarget;
                        motion = Motion.Recovery;
                        remaining = RecoverySeconds;
                        attackTarget = null;
                        strike?.Invoke(hit, 1);
                    }
                    break;
                case Motion.Stunned:
                case Motion.Recovery:
                    remaining -= dt;
                    if (remaining <= 0f) motion = Motion.Flight;
                    break;
            }
            if (Alive) Pose();
        }

        public void Hit(int damage)
        {
            if (!Alive || damage <= 0) return;
            health = Mathf.Max(0, health - damage);
            if (health == 0) defeated?.Invoke(this);
        }

        public bool Interrupt(float duration)
        {
            if (!IsWindingUp || duration <= 0f) return false;
            attackTarget = null;
            motion = Motion.Stunned;
            remaining = duration;
            Pose();
            return true;
        }

        private void Advance(float dt)
        {
            if (!core || !core.gameObject.activeInHierarchy) return;
            if (InReach(core))
            {
                BeginStrike(core);
                return;
            }
            for (int i = 0; i < structures.Length; i++)
            {
                if (visited[i] || !InReach(structures[i])) continue;
                // Each structure gets one encounter. An interruption lets this moth pass on.
                visited[i] = true;
                BeginStrike(structures[i]);
                return;
            }
            Vector3 destination = core.position;
            destination.y = transform.position.y;
            Face(destination);
            Vector3 previous = transform.position;
            transform.position = Vector3.MoveTowards(previous, destination, moveSpeed * dt);
            Velocity = (transform.position - previous) / dt;
        }

        private bool InReach(Transform target)
        {
            if (!target || !target.gameObject.activeInHierarchy) return false;
            Vector3 delta = target.position - transform.position;
            return delta.x * delta.x + delta.z * delta.z <= Reach * Reach;
        }

        private void BeginStrike(Transform target)
        {
            attackTarget = target;
            Face(target.position);
            motion = Motion.Windup;
            remaining = WindupSeconds;
        }

        private void Face(Vector3 worldPoint)
        {
            Vector3 direction = worldPoint - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > .0001f) transform.rotation = Quaternion.LookRotation(direction);
        }

        private void Pose()
        {
            float wave = Mathf.Sin(flutter);
            float fold = 25f + 21f * wave;
            float lift = .60f + .065f * wave;
            float thrust = 0f;
            if (motion == Motion.Windup)
            {
                float progress = 1f - Mathf.Clamp01(remaining / WindupSeconds);
                fold = Mathf.Lerp(40f, 72f, progress);
                lift += .26f * progress;
                thrust = -.13f * progress;
            }
            else if (motion == Motion.Recovery)
            {
                float progress = 1f - Mathf.Clamp01(remaining / RecoverySeconds);
                thrust = .35f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, progress * 2f));
                fold *= .5f;
            }
            else if (motion == Motion.Stunned)
            {
                fold = 3f;
                lift = .35f;
            }
            thorax.localPosition = new Vector3(0f, lift, thrust);
            leftWing.localRotation = Quaternion.AngleAxis(-fold, Vector3.forward);
            rightWing.localRotation = Quaternion.AngleAxis(fold, Vector3.forward);
        }

        private static Transform MakePart(string label, Transform parent, Mesh mesh, Material material)
        {
            var part = new GameObject(label);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }

        private void AcquireMeshes()
        {
            if (!wingMesh) wingMesh = BuildWing();
            if (!bodyMesh) bodyMesh = BuildBody();
            meshUsers++;
            holdsMeshes = true;
        }

        private void OnDestroy()
        {
            if (!holdsMeshes) return;
            holdsMeshes = false;
            if (--meshUsers != 0) return;
            if (wingMesh) Destroy(wingMesh);
            if (bodyMesh) Destroy(bodyMesh);
            wingMesh = null;
            bodyMesh = null;
        }

        private static Mesh BuildWing()
        {
            Vector2[] outline = {
                new Vector2(.02f,.22f), new Vector2(.25f,.42f), new Vector2(.57f,.55f),
                new Vector2(.77f,.49f), new Vector2(.86f,.32f), new Vector2(.78f,.12f),
                new Vector2(.54f,-.015f), new Vector2(.66f,-.19f), new Vector2(.59f,-.35f),
                new Vector2(.43f,-.43f), new Vector2(.21f,-.34f), new Vector2(.02f,-.12f)
            };
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Vector3 top = new Vector3(.36f,.105f,.065f), bottom = new Vector3(.36f,-.06f,.065f);
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
                var first = new Vector3(a.x, .03f * a.x, a.y);
                var second = new Vector3(b.x, .03f * b.x, b.y);
                AddFace(vertices, triangles, top, first, second, Vector3.up);
                AddFace(vertices, triangles, bottom, first, second, Vector3.down);
            }
            return MakeMesh("PlainButterfly_FoldedShellWing", vertices, triangles);
        }

        private static Mesh BuildBody()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float[] z = { -.47f,-.31f,-.10f,.07f,.17f,.24f,.34f,.385f };
            float[] r = { .006f,.058f,.078f,.104f,.085f,.098f,.073f,.006f };
            const int sides = 8;
            for (int ring = 0; ring < z.Length - 1; ring++)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a = Mathf.PI * 2f * i / sides, b = Mathf.PI * 2f * (i + 1) / sides;
                    var va = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    var vb = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0);
                    Vector3 p = va*r[ring] + Vector3.forward*z[ring];
                    Vector3 q = vb*r[ring] + Vector3.forward*z[ring];
                    Vector3 u = va*r[ring+1] + Vector3.forward*z[ring+1];
                    Vector3 v = vb*r[ring+1] + Vector3.forward*z[ring+1];
                    AddFace(vertices, triangles, p, q, u, va+vb);
                    AddFace(vertices, triangles, u, q, v, va+vb);
                }
            }
            for (int sign = -1; sign <= 1; sign+=2)
            {
                var tip = new Vector3(sign*.18f,.12f,.53f);
                var baseA = new Vector3(sign*.04f,.047f,.31f);
                var baseB = baseA + Vector3.right*.031f;
                AddFace(vertices, triangles, baseA, tip, baseB, Vector3.up);
                AddFace(vertices, triangles, baseA, tip, baseB, Vector3.down);
            }
            return MakeMesh("PlainButterfly_Thorax", vertices, triangles);
        }

        private static void AddFace(List<Vector3> vertices, List<int> indices, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            indices.Add(i);
            bool forward = Vector3.Dot(Vector3.Cross(b-a,c-a), outward) >= 0f;
            indices.Add(forward ? i+1 : i+2); indices.Add(forward ? i+2 : i+1);
        }

        private static Mesh MakeMesh(string name, List<Vector3> vertices, List<int> indices)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
