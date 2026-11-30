using System.Collections.Generic;
using UnityEngine;

namespace QiQiGame.Whitebox
{
    [DisallowMultipleComponent]
    public sealed class DemoTowerActions : MonoBehaviour
    {
        private const float ShellRange = 7f, CoralRange = 5f, HammerRange = 1.65f;
        private const float ShellSpeed = 8.8f, CoralSpeed = 6.5f;
        private const float ImpactTime = .22f, SwingTime = .50f;

        private sealed class Bolt
        {
            public Transform visual;
            public DemoButterfly target;
            public bool isPearl;
            public Vector3 velocity;
            public float remaining;
        }

        private struct HingePart
        {
            public Transform part;
            public Vector3 position;
            public Quaternion rotation;
        }

        private readonly List<HingePart> hammerParts = new List<HingePart>();
        private readonly List<Bolt> bolts = new List<Bolt>();
        private readonly Stack<Bolt> spare = new Stack<Bolt>();
        private readonly List<DemoButterfly> coralTargets = new List<DemoButterfly>(3);
        private Transform shell, coral, hammer, pearlSocket;
        private Vector3 axle;
        private Quaternion shellRest, hammerRest;
        private Material pearlMaterial, jadeMaterial, roseMaterial;
        private float shellDelay, coralDelay, hammerDelay;
        private DemoButterfly swingTarget;
        private float swing = -1f;
        private int resetVersion;

        public int ShellShotCount { get; private set; }
        public int ShellHitCount { get; private set; }
        public int CoralVolleyCount { get; private set; }
        public int CoralBoltCount { get; private set; }
        public int CoralHitCount { get; private set; }
        public int HammerSwingCount { get; private set; }
        public int HammerHitCount { get; private set; }
        public int InterruptCount { get; private set; }

        public void Configure(Transform shell, Transform coral, Transform hammer,
            Material pearl, Material jade, Material rose)
        {
            Clear();
            this.shell = shell;
            this.coral = coral;
            this.hammer = hammer;
            pearlMaterial = pearl;
            jadeMaterial = jade;
            roseMaterial = rose;
            pearlSocket = shell ? shell.Find("SinglePearl") : null;
            if (shell) shellRest = shell.localRotation;
            hammerParts.Clear();
            if (!hammer) return;
            hammerRest = hammer.localRotation;
            Transform pin = hammer.Find("Axle");
            axle = pin ? pin.localPosition : new Vector3(-.12f, .65f, 0f);
            foreach (Transform part in hammer)
            {
                if (part.name == "HammerLever" || part.name.StartsWith("CounterweightedHead_", System.StringComparison.Ordinal))
                    hammerParts.Add(new HingePart { part = part, position = part.localPosition, rotation = part.localRotation });
            }
        }

        public void Tick(float dt, IReadOnlyList<DemoButterfly> moths, Vector3 corePosition)
        {
            if (dt <= 0) return;
            if (!TickBolts(dt)) return;
            shellDelay -= dt;
            coralDelay -= dt;
            hammerDelay -= dt;

            if (shellDelay <= 0 && Active(shell))
            {
                DemoButterfly target = Choose(moths, shell.position, ShellRange, corePosition);
                if (target)
                {
                    Face(shell, target.AimPoint);
                    var origin = pearlSocket ? pearlSocket.position : shell.position + Vector3.up * .65f;
                    Launch(origin, target, true, pearlMaterial);
                    shellDelay = 1.05f;
                    ShellShotCount++;
                }
            }

            if (coralDelay <= 0 && Active(coral))
            {
                coralTargets.Clear();
                for (int i = 0; i < 3; i++)
                {
                    var target = Choose(moths, coral.position, CoralRange, corePosition, coralTargets);
                    if (!target) break;
                    coralTargets.Add(target);
                    Vector3 tip = i == 0 ? new Vector3(0f,1.36f,.04f) :
                        i == 1 ? new Vector3(-.6f,.85f,0f) : new Vector3(.65f,1.05f,-.1f);
                    Launch(coral.TransformPoint(tip), target, false, i == 1 ? jadeMaterial : roseMaterial);
                    CoralBoltCount++;
                }
                if (coralTargets.Count > 0) { coralDelay = 1.5f; CoralVolleyCount++; }
            }

            if (Active(hammer)) TickHammer(dt, moths);
            else if (swing >= 0f) FinishSwing();
        }

        private static bool Active(Transform tower) => tower && tower.gameObject.activeInHierarchy;
        private static float GroundDistanceSquared(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x * x + z * z;
        }

        private static DemoButterfly Choose(IReadOnlyList<DemoButterfly> moths, Vector3 origin,
            float range, Vector3 priorityPoint, List<DemoButterfly> exclude = null, bool interruptFirst = false)
        {
            DemoButterfly best = null;
            float score = float.PositiveInfinity;
            for (int i = 0; i < moths.Count; i++)
            {
                var m = moths[i];
                if (!m || !m.Alive || (exclude != null && exclude.Contains(m))) continue;
                var position = m.AimPoint;
                if (GroundDistanceSquared(position, origin) > range * range) continue;
                if (interruptFirst && best && best.IsWindingUp && !m.IsWindingUp) continue;
                float d = GroundDistanceSquared(position, priorityPoint);
                if (d < score || (interruptFirst && best && !best.IsWindingUp && m.IsWindingUp))
                {
                    best = m;
                    score = d;
                }
            }
            return best;
        }

        private static void Face(Transform tower, Vector3 point)
        {
            var direction = point - tower.position;
            if (direction.x * direction.x + direction.z * direction.z > .0001f)
                tower.rotation = Quaternion.Euler(0, -Mathf.Atan2(direction.z, direction.x) * Mathf.Rad2Deg, 0);
        }

        private void Launch(Vector3 origin, DemoButterfly target, bool isPearl, Material material)
        {
            Bolt bolt;
            if (spare.Count > 0) bolt = spare.Pop();
            else
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "TowerProjectile";
                go.transform.SetParent(transform, true);
                var collider = go.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                bolt = new Bolt { visual = go.transform };
            }

            bolt.isPearl = isPearl;
            bolt.target = target;
            bolt.remaining = isPearl ? ShellRange / ShellSpeed + .35f : 1.65f;
            Vector3 delta = target.AimPoint - origin;
            // Lead once at launch; the physical pearl then travels in a straight line.
            Vector3 lead = delta + target.Velocity * (delta.magnitude / ShellSpeed);
            bolt.velocity = lead.normalized * ShellSpeed;
            bolt.visual.position = origin;
            bolt.visual.localScale = isPearl ? Vector3.one * .24f : new Vector3(.14f, .14f, .36f);
            bolt.visual.GetComponent<Renderer>().sharedMaterial = material;
            bolt.visual.gameObject.SetActive(true);
            bolts.Add(bolt);
        }

        private bool TickBolts(float dt)
        {
            int version = resetVersion;
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var b = bolts[i];
                if (!b.target || !b.target.Alive) { Recycle(i); continue; }

                var start = b.visual.position;
                var aim = b.target.AimPoint;
                var next = b.isPearl ? start + b.velocity * dt : Vector3.MoveTowards(start, aim, CoralSpeed * dt);
                var segment = next - start;
                b.visual.position = next;
                if (!b.isPearl && segment.sqrMagnitude > .000001f)
                    b.visual.rotation = Quaternion.LookRotation(segment);
                float along = segment.sqrMagnitude > .000001f ?
                    Mathf.Clamp01(Vector3.Dot(aim - start, segment) / segment.sqrMagnitude) : 0f;
                if ((start + along * segment - aim).sqrMagnitude <= .28f * .28f)
                {
                    var target = b.target;
                    int damage = b.isPearl ? 2 : 1;
                    if (b.isPearl) ShellHitCount++; else CoralHitCount++;
                    Recycle(i);
                    target.Hit(damage);
                    // The last kill can synchronously finish the encounter and clear this pool.
                    if (resetVersion != version) return false;
                }
                else if ((b.remaining -= dt) <= 0f) Recycle(i);
            }
            return true;
        }

        private void Recycle(int index)
        {
            var b = bolts[index];
            b.visual.gameObject.SetActive(false);
            b.target = null;
            bolts.RemoveAt(index);
            spare.Push(b);
        }

        private void TickHammer(float dt, IReadOnlyList<DemoButterfly> moths)
        {
            if (swing < 0)
            {
                if (hammerDelay > 0f) return;
                swingTarget = Choose(moths, hammer.position, HammerRange, hammer.position, null, true);
                if (!swingTarget) return;
                Face(hammer, swingTarget.AimPoint);
                hammerDelay = 1.4f;
                swing = 0f;
                HammerSwingCount++;
            }

            float before = swing;
            swing += dt;
            float angle;
            if (swing < .10f) angle = Mathf.Lerp(0f, 21f, swing / .10f);
            else if (swing < ImpactTime) angle = Mathf.Lerp(21f, -69f, (swing - .10f) / (ImpactTime - .10f));
            else angle = Mathf.Lerp(-69f, 0f, (swing - ImpactTime) / (SwingTime - ImpactTime));
            PoseHammer(angle);

            if (before < ImpactTime && swing >= ImpactTime && swingTarget && swingTarget.Alive &&
                GroundDistanceSquared(hammer.position, swingTarget.AimPoint) <= HammerRange * HammerRange)
            {
                if (swingTarget.Interrupt(.5f)) InterruptCount++;
                HammerHitCount++;
                swingTarget.Hit(3);
            }
            if (swing >= SwingTime) FinishSwing();
        }

        private void PoseHammer(float angle)
        {
            var turn = Quaternion.AngleAxis(angle, Vector3.forward);
            foreach (var p in hammerParts)
            {
                if (!p.part) continue;
                p.part.localPosition = axle + turn * (p.position - axle);
                p.part.localRotation = turn * p.rotation;
            }
        }

        private void FinishSwing()
        {
            PoseHammer(0);
            swing = -1f;
            swingTarget = null;
        }

        public void Clear()
        {
            resetVersion++;
            while (bolts.Count > 0) Recycle(bolts.Count - 1);
            coralTargets.Clear();
            FinishSwing();
            if (hammer) hammer.localRotation = hammerRest;
            if (shell) shell.localRotation = shellRest;
            shellDelay = coralDelay = hammerDelay = 0f;
            ShellShotCount = ShellHitCount = CoralVolleyCount = CoralBoltCount = CoralHitCount = 0;
            HammerSwingCount = HammerHitCount = InterruptCount = 0;
        }

        private void OnDisable() => Clear();
    }
}
