using System;
using System.Collections.Generic;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;

static partial class Program
{
    /// <summary>Something to shoot at that only remembers how hard it was hit.</summary>
    class Dummy : IShootable
    {
        public float took;
        public bool Alive => true;
        public Vector3 Feet => Vector3.zero;
        public bool TakeHit(float damage, bool head, Vector3 at, Vector3 dir, bool knife = false, Limb limb = Limb.None)
        {
            took += damage;
            return false;
        }
    }

    /// <summary>Real shots on the range, high above everything: how much damage is left and how far under the dot they land.</summary>
    static void Bullets()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Range");
        Until("the range starts", () => Controls.enabled && Only<Player>());
        var p = Only<Player>();
        Expect(p.guns.ballistics, "the range has bullet drop, to try it out");
        var stand = new Vector3(0, 200, 0);
        var floor = new GameObject("Floor") { layer = Layers.World }.AddComponent<BoxCollider>();
        floor.size = new Vector3(4, 1, 4);
        floor.transform.position = stand - Vector3.up * 0.5f;
        var wall = new GameObject("Wall") { layer = Layers.World }.AddComponent<BoxCollider>();
        wall.size = new Vector3(60, 60, 1);
        var body = new GameObject("Dummy") { layer = Layers.Hit }.AddComponent<BoxCollider>();
        body.size = new Vector3(20, 20, 0.2f);
        var dummy = new Dummy();
        body.gameObject.AddComponent<HitPart>().owner = dummy;
        Vector3 eye = default, way = default, landed = default;
        p.guns.Fired += _ => (eye, way) = (p.view.transform.position, p.view.transform.forward);
        p.guns.Landed += at => landed = at;

        // metres under the dot, and the damage of one shot (all pellets)
        (float under, float damage) Shoot(string id, float far)
        {
            p.guns.Carry(id);
            p.guns.Current.stats.aimSpread = 0f;
            p.move.Teleport(stand, 0f);
            p.move.pitch = 0f;
            body.transform.position = stand + new Vector3(0, 1.6f, far + 0.1f);
            wall.transform.position = stand + new Vector3(0, 1.6f, far + 0.8f);
            Mouse.current.rightButton.Set(true);
            Wait(1.2f);
            dummy.took = 0f;
            landed = default;
            // the first gun in the way takes the bullet, unless it goes through: look at the damage first, then at the wall alone
            Mouse.current.leftButton.Set(true);
            Mini.Frame(Frame);
            Mouse.current.leftButton.Set(false);
            var damage = dummy.took;
            Wait(1.5f);
            body.transform.position = Vector3.down * 500f;
            Wait(0.1f);
            Mouse.current.leftButton.Set(true);
            Mini.Frame(Frame);
            Mouse.current.leftButton.Set(false);
            Expect(landed != default, $"the {id} reaches the wall at {far} m");
            var dot = eye + way * ((landed.z - eye.z) / way.z);
            Mouse.current.rightButton.Set(false);
            return (dot.y - landed.y, damage);
        }

        foreach (var w in WeaponData.All)
        {
            var spread = w.aimSpread;
            float lastLeft = 1f, lastDrop = 0f;
            var line = w.id.PadRight(8);
            foreach (var far in new[] { 5f, 25f, 50f, 100f, 150f, 200f })
            {
                var (under, damage) = Shoot(w.id, far);
                var left = damage / (w.damage * w.pellets);
                line += $" {far} m: {left * 100f:0}% {under * 100f:0} cm |";
                Expect(Mathf.Abs(left - Ballistics.Left(w, far)) < 0.02f, $"{w.id} at {far} m does {left}, not {Ballistics.Left(w, far)}");
                Expect(left <= lastLeft + 0.001f && under >= lastDrop - 0.01f, $"{w.id} never gets better with distance ({far} m: {left}, {under})");
                Expect(far > w.zero || Mathf.Abs(under) < 0.005f, $"{w.id} lands on the dot at {far} m, not {under} under it");
                (lastLeft, lastDrop) = (left, under);
            }
            Expect(lastLeft < 1f && lastDrop > 0.2f, $"{w.id} is worse far away");
            Console.WriteLine(line);
            p.guns.ballistics = false;
            var plain = Shoot(w.id, 150f);
            Expect(Mathf.Abs(plain.damage - w.damage * w.pellets) < 0.1f && Mathf.Abs(plain.under) < 0.01f, $"{w.id} is as it was in zombies mode ({plain})");
            p.guns.ballistics = true;
            w.aimSpread = spread;
        }
        Console.WriteLine("bullets: all well");
    }
}
