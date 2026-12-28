using System;
using UnityEngine;

namespace DeadSix
{
    /// <summary>What somebody is doing, all at once.</summary>
    [Flags]
    public enum Doing
    {
        Aim = 1, InAir = 2, Empty = 4, Reload = 8, Plate = 16, Knife = 32, Sprint = 64, Stab = 128, HandsUp = 256, Inject = 512, QuickHands = 1024, Crawl = 2048, Sit = 4096, Bandage = 8192,
    }

    /// <summary>Everything others need to know to draw you. Sent about 20 times a second, so it's packed small.</summary>
    public struct SoldierState
    {
        public Vector3 at;
        public float yaw, pitch;            // degrees; pitch up is positive
        public float speed;                 // metres a second over the ground
        public float crouch;                // 0..1
        public string gun;
        public int level;                   // how often the gun has been through the Temper Press
        public Doing doing;
        public float progress;              // of a reload, plate, injector or bandage 0..1 (the shotgun: see ShellReload); the knife: seconds; otherwise -1

        public static SoldierState Of(Player p)
        {
            var s = new SoldierState
            {
                at = p.transform.position,
                yaw = p.move.yaw,
                pitch = p.move.pitch,
                speed = p.move.Speed,
                crouch = p.move.crouch,
                gun = p.guns.Current.stats.id,
                level = p.guns.Current.level,
                doing = p.guns.Now(out var progress),
                progress = progress,
            };
            if (!p.move.grounded && p.move.airTime > 0.12f && !p.move.flying)
                s.doing |= Doing.InAir;
            if (p.move.sprinting)
                s.doing |= Doing.Sprint;
            if (p.move.seat && !p.move.hangs)
                s.doing |= Doing.Sit;
            return s;
        }

        public Msg Put(Msg m) => m.Put(at).Small(Mathf.Repeat(yaw, 360f), 0f, 360f).Small(pitch, -90f, 90f).Small(speed, 0f, 30f)
            .Put((byte)Mathf.RoundToInt(Mathf.Clamp01(crouch) * 255f)).Put((byte)Mathf.Max(0, Array.FindIndex(WeaponData.All, Is(gun))))
            .Put((byte)level).Put((ushort)doing).Small(progress, -1f, 9f);

        static Predicate<Weapon> Is(string gun) => w => w.id == gun;

        public static SoldierState Read(Msg m)
        {
            var s = new SoldierState { at = m.Vector(), yaw = m.Small(0f, 360f), pitch = m.Small(-90f, 90f), speed = m.Small(0f, 30f), crouch = m.Byte() / 255f };
            s.gun = WeaponData.All[Mathf.Min(m.Byte(), WeaponData.All.Length - 1)].id;
            s.level = Mathf.Min(m.Byte(), WeaponData.TopLevel);
            s.doing = (Doing)m.Short();
            s.progress = m.Small(-1f, 9f);
            return s;
        }
    }
}
