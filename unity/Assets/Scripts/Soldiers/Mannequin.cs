using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A player model to look at, from the debug menu: the man or the woman in some clothes, holding a pose where it was put.
    /// It isn't in the game: nobody sees it, bullets pass through it, and it makes no sound.
    /// </summary>
    public class Mannequin : Soldier
    {
        const int Most = 24;                        // a dressed one is a lot to draw: the oldest goes when there are more

        public static readonly string[] Poses = { "Standing", "Hands up", "Aiming a pistol", "Aiming a rifle", "Holding a rifle", "Crouching", "Running", "Sprinting" };

        static readonly List<Mannequin> all = new List<Mannequin>();

        /// <summary>The ones that stand on this map.</summary>
        public static List<Mannequin> Here
        {
            get
            {
                all.RemoveAll(m => !m);
                return all;
            }
        }

        protected override bool Person => false;     // others don't walk around it

        /// <summary>look: like "woman/Block" or "man/hoodie:2+pants", see Wardrobe. pose: one of Poses.</summary>
        public static Mannequin Spawn(string look, Vector3 at, float yaw, int pose)
        {
            while (Here.Count >= Most)
            {
                Destroy(all[0].gameObject);
                all.RemoveAt(0);
            }
            var m = Make<Mannequin>(0, "Model", look, false, at, yaw);
            m.silent = true;
            m.Pose(pose);
            all.Add(m);
            return m;
        }

        public static void Clear()
        {
            foreach (var m in Here)
                Destroy(m.gameObject);
            all.Clear();
        }

        /// <summary>Holds this one of Poses from now on. Running is on the spot.</summary>
        public void Pose(int pose)
        {
            var gun = "";
            (now.doing, now.crouch, now.speed, now.pitch, now.progress) = (0, 0f, 0f, 0f, -1f);
            atEase = true;
            switch (Poses[Mathf.Clamp(pose, 0, Poses.Length - 1)])
            {
                case "Hands up": now.doing = Doing.HandsUp; break;
                case "Aiming a pistol": (gun, now.doing, atEase) = ("jericho", Doing.Aim, false); break;
                case "Aiming a rifle": (gun, now.doing, atEase) = ("m4", Doing.Aim, false); break;
                case "Holding a rifle": gun = "m4"; break;
                case "Crouching": now.crouch = 1f; break;
                case "Running": now.speed = PlayerMove.WalkSpeed; break;
                case "Sprinting": (now.speed, now.doing) = (7f, Doing.Sprint); break;
            }
            Arm("");                // so the hands take hold again, at ease or not
            now.gun = gun;
        }
    }
}
