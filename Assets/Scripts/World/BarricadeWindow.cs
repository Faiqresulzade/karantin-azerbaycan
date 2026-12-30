// Baku Quarantine - pəncərə barrikadası: 6 taxta. Zombilər bayırdan taxtaları bir-bir qoparır və içəri dırmaşır,
// oyunçu saxlayaraq bərpa edir (taxta başına +10, raund limiti janrdaki kimi; Sürət İçkisi 2× sürətli).
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Zombies;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class BarricadeWindow : Interactable
    {
        public int Index;
        public int Zone = 1;
        public Transform Outside;     // zombinin doğulduğu/gözlədiyi nöqtə (binanın içində)
        public Transform Inside;      // küçə tərəfdə enmə nöqtəsi (NavMesh üzərində)
        public Transform[] Boards = new Transform[0];

        public static List<BarricadeWindow> All => SceneRegistry.Get<BarricadeWindow>(w => w.Index);

        Vector3[] _boardHome;
        Quaternion[] _boardRot;
        int _shown = -1;
        readonly float[] _anim = new float[GameConfig.BoardsPerWindow];
        readonly bool[] _slam = new bool[GameConfig.BoardsPerWindow];
        float _rattleCheck; bool _rattle, _rattleWas; int _drawn = -1;
        static readonly Queue<float> _debrisUntil = new Queue<float>();

        public override bool Repeating => true;
        public override bool Silent => true;
        public override bool LowersWeapon => true;
        public override float Range => 2.4f;
        public override float RepeatInterval(InteractContext c) => GameConfig.BoardRepairTime * Perks.RepairMul(c.PerkMask);

        public int BoardCount => WorldState.Instance != null ? WorldState.Instance.BoardsAt(Index) : GameConfig.BoardsPerWindow;

        public override string Prompt(InteractContext c)
        {
            if (c.World == null) return "";
            return c.World.BoardsAt(Index) < GameConfig.BoardsPerWindow ? Loc.Get("rebuild") : "";
        }

        public override bool ServerUse(InteractContext c) => c.World != null && c.World.ServerRepairBoard(Index, c.Stats);

        void Awake()
        {
            _boardHome = new Vector3[Boards.Length];
            _boardRot = new Quaternion[Boards.Length];
            for (int i = 0; i < Boards.Length; i++) if (Boards[i]) { _boardHome[i] = Boards[i].localPosition; _boardRot[i] = Boards[i].localRotation; }
        }

        void Update()
        {
            int n = BoardCount;
            if (n != _shown)
            {
                if (_shown >= 0)
                {
                    if (n > _shown) { for (int i = _shown; i < n && i < _anim.Length; i++) { _anim[i] = 1f; _slam[i] = true; } }   // bərpa: taxta yerdən uçub gəlir
                    else
                    {
                        // qoparıldı: quru çatlama, taxta zombinin tərəfinə (binaya) atılır
                        ProcAudio.PlayAt(ArtLibrary.RandomSound("World/WoodBreak") ?? ProcAudio.WoodCrack(), transform.position + Vector3.up * 1.1f, 0.9f, 28f);
                        for (int i = n; i < _shown && i < Boards.Length; i++) TearDebris(Boards[i]);
                    }
                }
                _shown = n;
            }
            // zombi pəncərədə taxtanı dartırsa üst taxta titrəyir (yoxlama saniyədə 4 dəfə)
            if (Time.time >= _rattleCheck)
            {
                _rattleCheck = Time.time + 0.25f;
                _rattle = false;
                if (Outside != null && n > 0)
                    foreach (var z in ZombieAI.Active)
                        if (z != null && z.Phase.Value == ZombiePhase.Tearing && (z.transform.position - Outside.position).sqrMagnitude < 1.5f) { _rattle = true; break; }
            }
            // sakit pəncərə: taxtalar yerindədir, heç nə yazılmır
            bool moving = _rattle || _rattleWas || n != _drawn;
            for (int i = 0; !moving && i < n && i < _anim.Length; i++) moving = _anim[i] > 0f || _slam[i];
            if (!moving) return;
            _rattleWas = _rattle; _drawn = n;
            for (int i = 0; i < Boards.Length; i++)
            {
                var b = Boards[i];
                if (!b) continue;
                bool on = i < n;
                if (b.gameObject.activeSelf != on) b.gameObject.SetActive(on);
                if (!on || i >= _anim.Length) continue;
                _anim[i] = Mathf.MoveTowards(_anim[i], 0f, Time.deltaTime * 3.2f);
                float e = _anim[i] * _anim[i];                       // sürətlə gəlir, yumşaq oturur
                var rot = _boardRot[i] * Quaternion.Euler(70f * e, 0f, 25f * e);
                if (_rattle && i == n - 1) rot *= Quaternion.Euler(Random.Range(-3f, 3f), 0f, Random.Range(-4f, 4f));
                b.localPosition = _boardHome[i] + new Vector3(0, -0.9f, 0.9f) * e;
                b.localRotation = rot;
                if (_slam[i] && _anim[i] <= 0f)
                {
                    _slam[i] = false;
                    ProcAudio.PlayAt(ArtLibrary.RandomSound("World/WoodHammer") ?? ProcAudio.BoardSlam(), b.position, 0.8f, 22f);
                    BakuQuarantine.Gameplay.HitFx.Dust(b.position, transform.forward, 0.3f); BakuQuarantine.Gameplay.HitFx.Shower(b.position + transform.forward * 0.04f, transform.forward, 3f, 2.6f, new Color(1f, 0.74f, 0.4f));      // mismar
                }
            }
        }

        /// <summary>Qoparılan taxtanın surəti fizika ilə binaya tərəf uçur (2.2 s), toz qalxır; eyni anda ən çox 10.</summary>
        void TearDebris(Transform b)
        {
            if (b == null) return;
            while (_debrisUntil.Count > 0 && _debrisUntil.Peek() < Time.time) _debrisUntil.Dequeue();
            var cam = Camera.main;
            if (_debrisUntil.Count >= 10 || (cam != null && (cam.transform.position - b.position).sqrMagnitude > 40f * 40f)) return;
            var go = Instantiate(b.gameObject, b.position, b.rotation);
            go.name = "BoardDebris"; go.SetActive(true);
            go.transform.localScale = b.lossyScale;
            go.layer = Layers.IgnoreRaycast;
            if (!go.TryGetComponent<Collider>(out _)) go.AddComponent<BoxCollider>();
            var rb = go.AddComponent<Rigidbody>(); rb.mass = 2f;
            rb.linearVelocity = -transform.forward * Random.Range(2f, 3.5f) + Vector3.up * Random.Range(1f, 2.5f) + transform.right * Random.Range(-1.5f, 1.5f);
            rb.angularVelocity = Random.insideUnitSphere * 9f;
            BakuQuarantine.Gameplay.HitFx.Splinters(b.position, -transform.forward);
            _debrisUntil.Enqueue(Time.time + 2.2f);
            Destroy(go, 2.2f);
        }
    }
}
