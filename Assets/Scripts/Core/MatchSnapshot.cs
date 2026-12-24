// Karantin Azərbaycan - matçın surəti: raund, xəritənin vəziyyəti (qapılar, generatorlar, möhürlər, sandıqlar, hissələr) və hər
// oyunçunun xalı, silahları, içkiləri. Üç yerdə işlənir: tək oyunu saxlayıb davam etmək (SaveSlot), host çıxanda oyunun başqa
// telefonda davam etməsi (HostMigration) və Zaman Bombası. Zombilər saxlanmır: raund əvvəldən başlayır.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public sealed class MatchSnapshot
    {
        const byte Version = 2;       // 1: davam sayı əvəzinə bir bool (SecondChance)

        public sealed class PlayerPart
        {
            public string Pid = "", Name = "";
            public int Char, Points, Earned, Kills, Heads, Revives, Downs, Doors, Boards, Spent, GenMask, Claimed, Notified;
            public int Perks, ExtraPerks, Gadget;
            public float GadgetCharge, Yaw;
            public Vector3 Pos;
            /// <summary>Silahlar və avadanlıq (WeaponSystem.CaptureLoadout düzülüşü).</summary>
            public int[] Load = Array.Empty<int>();

            public PlayerPart Copy() { var p = (PlayerPart)MemberwiseClone(); p.Load = (int[])Load.Clone(); return p; }

            internal void Xfer(Io x)
            {
                x.X(ref Pid); x.X(ref Name); x.X(ref Char); x.X(ref Points); x.X(ref Earned); x.X(ref Kills); x.X(ref Heads); x.X(ref Revives); x.X(ref Downs);
                x.X(ref Doors); x.X(ref Boards); x.X(ref Spent); x.X(ref GenMask); x.X(ref Claimed); x.X(ref Notified);
                x.X(ref Perks); x.X(ref ExtraPerks); x.X(ref Gadget); x.X(ref GadgetCharge); x.X(ref Yaw);
                x.X(ref Pos.x); x.X(ref Pos.y); x.X(ref Pos.z); x.X(ref Load);
            }
        }

        public string Map = "";
        /// <summary>Round - davam edəndə başlayacaq raund.</summary>
        public int Rules, Round, BossRound, SpecialRound, HookRound;
        public float DropInc, DropAt;
        // xəritə
        public long Doors;
        public byte[] Boards = Array.Empty<byte>(), Gens = Array.Empty<byte>(), Seals = Array.Empty<byte>(), Souls = Array.Empty<byte>(), Chests = Array.Empty<byte>();
        public int BoxLocation, BoxUses, SoloQr, PartMask, PartSeed, Built, Fizz;
        public bool BoxMoved;
        /// <summary>Oyun bitəndən sonra neçə dəfə video ilə davam etdirilib (ən çox GameConfig.ContinuesPerMatch; belə oyun liderlər cədvəlinə düşmür).</summary>
        public int Continues;
        /// <summary>Sonradan əlavə olunan mexanikaların vəziyyəti (WorldState.CaptureExtra düzülüşü).</summary>
        public int[] Extra = Array.Empty<int>();
        public List<PlayerPart> Players = new List<PlayerPart>();

        void Xfer(Io x)
        {
            x.X(ref Map); x.X(ref Rules); x.X(ref Round); x.X(ref BossRound); x.X(ref SpecialRound); x.X(ref HookRound); x.X(ref DropInc); x.X(ref DropAt);
            x.X(ref Doors); x.X(ref Boards); x.X(ref Gens); x.X(ref Seals); x.X(ref Souls); x.X(ref Chests);
            x.X(ref BoxLocation); x.X(ref BoxUses); x.X(ref SoloQr); x.X(ref PartMask); x.X(ref PartSeed); x.X(ref Built); x.X(ref Fizz); x.X(ref BoxMoved); if (x.Ver == 1) { bool b = Continues > 0; x.X(ref b); Continues = b ? 1 : 0; } else x.X(ref Continues); x.X(ref Extra);
            int n = Players.Count; x.X(ref n);
            for (int i = 0; i < n && i < 8; i++)
            {
                if (x.Reading) Players.Add(new PlayerPart());
                Players[i].Xfer(x);
            }
        }

        public PlayerPart Of(string pid) => Players.Find(p => p.Pid == pid);

        public byte[] ToBytes()
        {
            using var ms = new MemoryStream(1024);
            using (var w = new BinaryWriter(ms)) { w.Write((byte)'B'); w.Write((byte)'Q'); w.Write(Version); Xfer(new Io { W = w, Ver = Version }); w.Write((byte)0xA5); }
            return ms.ToArray();
        }

        /// <summary>Pozulmuş və ya başqa versiyadan qalan yazıda null.</summary>
        public static MatchSnapshot From(byte[] data)
        {
            if (data == null || data.Length < 8) return null;
            try
            {
                using var r = new BinaryReader(new MemoryStream(data));
                if (r.ReadByte() != 'B' || r.ReadByte() != 'Q') return null;
                byte ver = r.ReadByte(); if (ver < 1 || ver > Version) return null;
                var s = new MatchSnapshot();
                s.Xfer(new Io { R = r, Ver = ver });
                return r.ReadByte() == 0xA5 && s.Round > 0 && s.Players.Count > 0 ? s : null;
            }
            catch (Exception e) { Debug.LogWarning("[BQ] Matç surəti oxunmadı: " + e.Message); return null; }
        }

        /// <summary>Yazma və oxuma eyni ardıcıllıqla (bir siyahı) getsin deyə ikitərəfli axın.</summary>
        internal sealed class Io
        {
            public BinaryWriter W; public BinaryReader R; public byte Ver;
            public bool Reading => R != null;
            public void X(ref int v) { if (W != null) W.Write(v); else v = R.ReadInt32(); }
            public void X(ref long v) { if (W != null) W.Write(v); else v = R.ReadInt64(); }
            public void X(ref float v) { if (W != null) W.Write(v); else v = R.ReadSingle(); }
            public void X(ref bool v) { if (W != null) W.Write(v); else v = R.ReadBoolean(); }
            public void X(ref string v) { if (W != null) W.Write(v ?? ""); else v = R.ReadString(); }
            public void X(ref byte[] v)
            {
                if (W != null) { W.Write((ushort)v.Length); W.Write(v); }
                else { int n = R.ReadUInt16(); v = R.ReadBytes(n); }
            }
            public void X(ref int[] v)
            {
                if (W != null) { W.Write((ushort)v.Length); foreach (int i in v) W.Write(i); }
                else { v = new int[R.ReadUInt16()]; for (int i = 0; i < v.Length; i++) v[i] = R.ReadInt32(); }
            }
        }
    }

    /// <summary>Tək oyunun yaddaşı: bir yuva. Hər raundun əvvəlində və oyundan çıxanda yazılır, oyun bitəndə silinir.</summary>
    public static class SaveSlot
    {
        static MatchSnapshot _cached; static bool _read;
        static string FilePath => Path.Combine(Application.persistentDataPath, "match.sav");

        public static MatchSnapshot Peek()
        {
            if (_read) return _cached;
            _read = true;
            try { if (File.Exists(FilePath)) _cached = MatchSnapshot.From(File.ReadAllBytes(FilePath)); }
            catch (Exception e) { Debug.LogWarning("[BQ] Yaddaş oxunmadı: " + e.Message); }
            return _cached;
        }

        public static void Write(MatchSnapshot s)
        {
            if (s == null) return;
            _cached = s; _read = true;
            try
            {
                string tmp = FilePath + ".tmp";
                File.WriteAllBytes(tmp, s.ToBytes());          // yarımçıq yazı köhnə yaddaşı pozmasın
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception e) { Debug.LogWarning("[BQ] Yaddaş yazılmadı: " + e.Message); }
        }

        public static void Clear()
        {
            _cached = null; _read = true;
            try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch (Exception) { }
        }
    }
}
