using UnityEngine;
using UnityEngine.Rendering;

// Local visual effects. No additional traffic and no consumption of the bot RNG.
public sealed partial class Arena
{
    struct CombatCounters
    {
        public int id, life, shots, taken;
        public bool known;
    }

    readonly CombatCounters[] observed = new CombatCounters[8];
    Command observedRound;
    int observedTrigger;
    SparkBatch sparks;

    void LateUpdate()
    {
        UpdateLaser();
        if (game == null || input == null || !CanPlay || game.Find(game.you) == null)
        {
            if (observedRound != null)
            {
                sparks?.Clear();
                observedRound = null;
            }
            return;
        }

        // Match instances alternate on snapshot receipt. The local command lasts a round.
        if (observedRound != input)
        {
            observedRound = input;
            observedTrigger = input.trigger;
            attackSide = null;
            fireFeedbackUntil = 0;
            System.Array.Clear(observed, 0, observed.Length);
            if (!reduceMotion) sparks ??= new SparkBatch(view.Cam);
            sparks?.Clear();
        }
        bool particles = !reduceMotion && sparks != null && sparks.Available;
        if (observedTrigger != input.trigger)
        {
            observedTrigger = input.trigger;
            if (particles && weapon.gameObject.activeInHierarchy)
                sparks.Muzzle((LeftShot ? offhand : weapon).GetChild(0).position, true);
        }
        foreach (var player in game.players)
        {
            ref var old = ref observed[player.station];
            bool same = old.known && old.id == player.id && old.life == player.life;
            bool shot = same && player.shots > old.shots;
            bool hit = same && player.taken > old.taken;
            old = new CombatCounters { known = true, id = player.id, life = player.life, shots = player.shots, taken = player.taken };
            if (!shot && !hit) continue;
            if (player.id == game.you)
            {
                if (hit) attackSide = DamageDirection(player.attacker);
                if (hit && blood && particles) sparks.Wound();
                continue;
            }
            if (!actors.TryGetValue(player.id, out var actor)) continue;
            if (game.spatial && !actor.gameObject.activeInHierarchy) continue;
            if (shot && hp > 0) effects.Remote(player, actor.position);
            if (!particles) continue;
            if (game.cover != null && !game.cover.Visible(player) && !(hit && player.attacker == game.you))
                continue;
            bool soldier = player.id < 0;
            if (shot && player.hp > 0)
            {
                var barrel = soldier ? actor.Find("Soldier/Sidearm/Flash") : null;
                sparks.Muzzle(barrel ? barrel.position : actor.position + actor.forward * .155f, false);
            }
            if (hit)
            {
                // The host reports damage, not a contact point. Approximate the local
                // contact from the recorded ray, keeping it on the moving avatar.
                Vector3 delta = actor.position - view.Cam.transform.position;
                Vector3 offset = soldier ? Vector3.down * .35f : Vector3.zero;
                if (player.attacker == game.you)
                {
                    var aim = heading * input.aim;
                    float along = Vector3.Dot(delta, aim);
                    if (along > 0)
                    {
                        var miss = aim * along - delta;
                        var side = actor.right;
                        float lateral = Mathf.Clamp(Vector3.Dot(miss, side), -.18f, .18f);
                        offset = side * lateral + Vector3.up * Mathf.Clamp(miss.y, soldier ? -1.55f : -.1f, .1f);
                    }
                }
                var contact = actor.position + offset - delta.normalized * .19f;
                if (game.cover?.UsesDepth != true || view.Room.Clear(contact))
                    sparks.Hit(contact, player.hp == 0);
            }
        }
        if (particles) sparks.UpdateMesh();
    }

    void OnDisable()
    {
        effects?.Stop();
        sparks?.Release();
        sparks = null;
        observedRound = null;
    }

    // One dynamic mesh, fixed storage and a single transparent pass for all bursts.
    // World hits stay on the target plane as the phone moves. First-person particles
    // share the weapon's camera space so nearby streaks cannot cross the near clip.
    sealed class SparkBatch
    {
        const int Limit = 144;
        struct Spark
        {
            public Vector3 position, velocity;
            public float start, life, width, gravity;
            public Color32 tint;
            public bool local;
        }
        readonly Spark[] pool = new Spark[Limit];
        readonly Vector3[] vertices = new Vector3[4 * Limit];
        readonly Color32[] colors = new Color32[4 * Limit];
        readonly int[] indices = new int[6 * Limit];
        readonly System.Random random = new System.Random();
        readonly Camera camera;
        readonly Transform lens;
        readonly Mesh mesh;
        readonly Material material;
        readonly MeshRenderer renderer;
        int count;
        public bool Available => renderer;

        public SparkBatch(Camera cam)
        {
            camera = cam;
            lens = cam.transform;
            var shader = Resources.Load<Shader>("CombatSparks");
            if (!shader || !shader.isSupported) return;
            material = new Material(shader);
            mesh = new Mesh { name = "Combat sparks" };
            mesh.MarkDynamic();
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < Limit; i++)
            {
                int n = 4 * i, k = 6 * i;
                uv[n] = new Vector2(-1, -1);
                uv[n+1] = new Vector2(1, -1);
                uv[n+2] = new Vector2(1, 1);
                uv[n+3] = new Vector2(-1, 1);
                indices[k] = indices[k+3] = n;
                indices[k+1] = n+1;
                indices[k+2] = indices[k+4] = n+2;
                indices[k+5] = n+3;
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 24);
            var go = new GameObject("Combat sparks");
            go.transform.SetParent(lens, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        public void Release()
        {
            if (renderer) Destroy(renderer.gameObject);
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }

        public void Clear()
        {
            count = 0;
            if (renderer) renderer.enabled = false;
        }

        float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

        void Emit(Vector3 origin, Vector3 velocity, float life, float size, float gravity, Color32 color, bool local)
        {
            if (count == Limit) return;
            pool[count++] = new Spark { position = origin, velocity = velocity, start = Time.time,
                life = life, width = size, gravity = gravity, tint = color, local = local };
        }

        public void Muzzle(Vector3 point, bool local)
        {
            var origin = local ? lens.InverseTransformPoint(point) : point;
            for (int i = 0; i < 12; i++)
            {
                float angle = Range(0, 2 * Mathf.PI);
                var v = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) + .25f, Range(.4f, 1.4f));
                v = local ? v * Range(.3f, .89f) : lens.TransformDirection(new Vector3(v.x,v.y,-v.z)) * Range(.7f, 2);
                Emit(origin, v, Range(.055f, .155f), local ? Range(.0018f,.004f) : Range(.007f,.016f),
                    local ? 2 : 6, new Color32(255,(byte)Range(130,234),58,255), local);
            }
        }

        public void Hit(Vector3 point, bool lethal)
        {
            for (int i = 0; i < (lethal ? 28 : 17); i++)
            {
                float angle = Range(0, 2 * Mathf.PI);
                var v = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) + .32f, Range(-.7f, -.15f));
                Emit(point, lens.TransformDirection(v) * Range(.55f, 2.55f), Range(.12f,.32f),
                    Range(.009f,.025f), 6, i % 3 == 0 ? new Color32(245,255,250,255) :
                    new Color32(44,240,218,255), false);
            }
        }

        public void Wound()
        {
            // Keep the reticle clear. Two coral sprays move in from the screen edges.
            for (int side = -1; side <= 1; side += 2)
            {
                var world = camera.ViewportToWorldPoint(new Vector3(.5f + .48f * side, Range(.39f,.68f), .25f));
                var origin = lens.InverseTransformPoint(world);
                for (int i = 0; i < 11; i++)
                    Emit(origin, new Vector3(-side * Range(.07f,.28f), Range(-.3f,.37f), 0),
                        Range(.11f,.29f), Range(.0016f,.0045f), 1.1f, new Color32(245,49,36,235), true);
            }
        }

        public void UpdateMesh()
        {
            int visible = 0;
            for (int i = count - 1; i >= 0; i--)
            {
                var p = pool[i];
                float t = Time.time - p.start;
                if (t >= p.life) { pool[i] = pool[--count]; continue; }
                var center = p.position + t * p.velocity - Vector3.up * (.5f * p.gravity * t * t);
                var speed = p.velocity - Vector3.up * (p.gravity * t);
                if (!p.local)
                {
                    center = lens.InverseTransformPoint(center);
                    speed = lens.InverseTransformDirection(speed);
                }
                if (center.z < .08f) continue;
                speed.z = 0;
                float fade = 1 - t / p.life;
                var axis = speed.normalized;
                var width = new Vector3(-axis.y, axis.x, 0) * (p.width * (.45f + .55f * fade));
                var length = axis * p.width + speed * (.013f * fade);
                int n = 4 * visible++;
                vertices[n] = center - width - length;
                vertices[n+1] = center + width - length;
                vertices[n+2] = center + width + length;
                vertices[n+3] = center - width + length;
                p.tint.a = (byte)(p.tint.a * fade);
                colors[n] = colors[n+1] = colors[n+2] = colors[n+3] = p.tint;
            }
            if (renderer.enabled != (visible > 0)) renderer.enabled = visible > 0;
            if (visible == 0) return;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0, visible * 6, 0, false);
        }
    }
}
