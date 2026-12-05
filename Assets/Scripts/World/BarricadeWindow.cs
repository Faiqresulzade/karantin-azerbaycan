// Baku Quarantine - pəncərə barrikadası (BO2): 6 taxta. Zombilər bayırdan taxtaları bir-bir qoparır və içəri dırmaşır,
// oyunçu saxlayaraq bərpa edir (taxta başına +10, raund limiti BO2-dəki kimi; Sürət İçkisi 2× sürətli).
using System.Collections.Generic;
using BakuQuarantine.Core;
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
        int _shown = -1;
        readonly float[] _anim = new float[GameConfig.BoardsPerWindow];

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
            for (int i = 0; i < Boards.Length; i++) if (Boards[i]) _boardHome[i] = Boards[i].localPosition;
        }

        void Update()
        {
            int n = BoardCount;
            if (n != _shown)
            {
                if (_shown >= 0)
                {
                    if (n > _shown) for (int i = _shown; i < n && i < _anim.Length; i++) _anim[i] = 1f;           // bərpa: taxta uçub gəlir
                    else ProcAudio.PlayAt(ProcAudio.Swipe(), transform.position, 0.6f, 25f);                     // qoparıldı
                }
                _shown = n;
            }
            for (int i = 0; i < Boards.Length; i++)
            {
                var b = Boards[i];
                if (!b) continue;
                bool on = i < n;
                if (b.gameObject.activeSelf != on) b.gameObject.SetActive(on);
                if (!on || i >= _anim.Length) continue;
                _anim[i] = Mathf.MoveTowards(_anim[i], 0f, Time.deltaTime * 4f);
                b.localPosition = _boardHome[i] + new Vector3(0, 0, 1.2f) * _anim[i];
            }
        }
    }
}
