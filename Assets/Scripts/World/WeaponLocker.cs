// Karantin Azərbaycan - silah şkafı (BO2 Weapon Locker): bir silah saxlayır, növbəti oyunda götürmək olur. Əllər doludursa
// əldəki silahla dəyişir. Patron olduğu kimi qalır.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class WeaponLocker : Interactable
    {
        public Transform Door;
        public Light Glow;

        static bool CanStore(InteractContext c, out int id)
        {
            id = c.Weapons != null && !c.Weapons.LastStand ? c.Weapons.CurrentWeaponId : -1;
            if (id < 0 || !c.Weapons.HasWeapon(id) || id == Weapons.StartPistol) return false;
            var d = Weapons.Get(id);
            return !d.IsWonder || d.InBox;                 // xəritənin öz möcüzə silahı saxlanmır
        }

        static bool HandsFull(InteractContext c)
        {
            for (int i = 0; i < c.Weapons.SlotCount; i++) if (c.Weapons.SlotWeapon(i) < 0) return false;
            return true;
        }

        public override string Prompt(InteractContext c)
        {
            if (c.Stats == null || c.Weapons == null) return "";
            if (!c.Stats.ProfileOn.Value) return Loc.Get("profile_off");
            int l = c.Stats.Locker.Value;
            if (l == 0) return CanStore(c, out int id) ? Loc.Format("locker_store", Weapons.DisplayName(id, c.Weapons.IsUpgraded(id))) : Loc.Get("locker_empty");
            int have = Profile.LockerId(l);
            if (c.Weapons.HasWeapon(have)) return Loc.Get("locker_have");
            string name = Weapons.DisplayName(have, Profile.LockerUpgraded(l));
            if (!HandsFull(c)) return Loc.Format("locker_take", name);
            return CanStore(c, out _) || c.Weapons.CurrentWeaponId == Weapons.StartPistol ? Loc.Format("locker_swap", name) : "";
        }

        public override bool ServerUse(InteractContext c)
        {
            if (c.Stats == null || c.Weapons == null || !c.Stats.ProfileOn.Value || c.Health == null || c.Health.WhosWhoActive.Value) return false;
            int l = c.Stats.Locker.Value;
            bool can = CanStore(c, out int cur);
            if (l == 0)
            {
                if (!can) return false;
                c.Stats.Locker.Value = Pack(c, cur);
                c.Weapons.LockerRpc(-1, false, 0, cur);
                return true;
            }
            int take = Profile.LockerId(l);
            if (c.Weapons.HasWeapon(take)) return false;
            bool full = HandsFull(c);
            if (full && !can && cur != Weapons.StartPistol) return false;
            bool store = full && can;
            c.Stats.Locker.Value = store ? Pack(c, cur) : 0;
            c.Weapons.LockerRpc(take, Profile.LockerUpgraded(l), Profile.LockerAttach(l), store ? cur : -1);
            return true;
        }

        static int Pack(InteractContext c, int id) => Profile.PackLocker(id, c.Weapons.IsUpgraded(id), (int)c.Weapons.AttachOf(id));

        void Update()
        {
            var me = BakuQuarantine.Player.PlayerStats.Local;
            bool full = me != null && me.Locker.Value != 0;
            if (Glow && Glow.enabled != full) Glow.enabled = full;
            bool near = me != null && (me.transform.position - transform.position).sqrMagnitude < 9f;
            if (Door) Door.localRotation = Quaternion.Slerp(Door.localRotation, Quaternion.Euler(0, near ? -75f : 0f, 0), Time.deltaTime * 4f);
        }
    }
}
