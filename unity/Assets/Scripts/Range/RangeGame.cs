using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace DeadSix
{
    /// <summary>
    /// The shooting range: puts you at the firing line with every gun, and sends zombies when you ask for them.
    /// The place itself is made by the menu Dead Six, Build the shooting range (Editor/RangeBuilder.cs).
    /// </summary>
    public class RangeGame : GameBase
    {
        const int MostZombies = 24, EachTime = 6;
        const string Keys = "WASD walk     SHIFT sprint     SPACE jump     C crouch     LEFT CLICK shoot     RIGHT CLICK aim     R reload     V knife\n" +
            "MOUSE WHEEL or Q next gun     Z send zombies     T walking or running     X clear     ESC pause";

        public Transform zombieField;       // zombies rise around here...
        public Vector2 fieldSize = new Vector2(20, 14);     // ...within this many metres

        bool runners;

        protected override void SetUp()
        {
            hud.Help(Keys);
            player.guns.Wear(SoldierLooks.Mine);    // Muzz: "i cant apply the player model in shotting range pause menu"
            player.guns.ballistics = true;          // the same as in PvP and raids, to try it out
            player.Died += () => StartCoroutine(StandUpAgain());
        }

        protected override void WarmedUp() => player.guns.Show(4);

        protected override void Play(float dt)
        {
            if (Controls.Runners)
            {
                runners = !runners;
                hud.Say(runners ? "The next zombies run" : "The next zombies walk");
            }
            if (Controls.SendZombies)
                Send();
            if (Controls.ClearZombies)
            {
                Clear();
                Fx.Clean();
            }
            var alive = 0;
            foreach (var z in Zombie.All)
                if (z.Alive)
                    alive++;
            hud.Count(alive);
        }

        void Send()
        {
            for (var i = 0; i < EachTime && Zombie.All.Count < MostZombies; i++)
            {
                var at = zombieField.TransformPoint(new Vector3(Random.Range(-0.5f, 0.5f) * fieldSize.x, 0, Random.Range(-0.5f, 0.5f) * fieldSize.y));
                if (!NavMesh.SamplePosition(at, out var spot, 3f, NavMesh.AllAreas))
                    continue;
                var dice = Random.value;
                Zombie.Spawn(dice < 0.6f ? "walker" : dice < 0.85f ? "runner" : "brute", spot.position, player, runners);
            }
        }

        static void Clear()
        {
            foreach (var z in Zombie.All)
                Destroy(z.gameObject);
        }

        IEnumerator StandUpAgain()
        {
            Controls.enabled = false;
            hud.Say("They got you. Back to the firing line...");
            yield return new WaitForSeconds(2.5f);
            Clear();
            player.StandUp(start.position, start.eulerAngles.y);
            Controls.enabled = !paused;
        }
    }
}
