using Redline;
using UnityEngine;

namespace DeadSix
{
    public partial class RaidGame
    {
        // Extend only private E30 packets. The base report already carries pose,
        // velocity, steering angle, handbrake, engine revs and engine load.
        static Msg PutRedline(Car c, Msg m)
        {
            var sim = c.Drive.Sim;
            if (!Net.PrivateRaid || !sim) return m;
            int flags = (int)sim.Spec | (c.Drive.Coachwork.Lights ? 4 : 0) | (sim.Brake > .06f ? 8 : 0) |
                ((Mathf.Clamp(sim.Gear, -1, 5) + 1) << 4) | (sim.Running ? 128 : 0);
            static byte Unit(float f) => (byte)Mathf.RoundToInt(Mathf.Clamp01(f) * 255);
            return m.Put((byte)flags).Put(Unit(sim.Boost)).Put(Unit(sim.Nitrous)).Put(Unit(sim.Bottle));
        }

        bool AllowRedlineReport(Car c, Msg m, int by, bool sits)
        {
            if (!Net.PrivateRaid || !c.Drive.Sim) return true;
            if (m.Left != 4) return false;
            var owner = Of(c).owner;
            if (sits && owner != 0 && owner != by) return false;
            // The normal drive report has already been read. Check its package
            // extension before accepting even a pose or seat change from a peer.
            int spec = m.Bytes[m.Length - m.Left] & 3;
            if (spec > (int)PowerSpec.Club) return false;
            // A host also forwards reports from guests. Check the original
            // sender both when entering Club and when switching it back.
            if (spec != (int)PowerSpec.Club && !c.Drive.Sim.Club) return true;
            if (!Net.ClubDriver(by) || owner != 0 && owner != by) return false;
            // A collision can wake a parked car on a different computer.
            // Only the driver may change a shared car's package.
            return owner != 0 || sits || Of(c).by == by || spec == (int)c.Drive.Sim.Spec;
        }

        static void ReadRedline(Car c, Msg m, bool sits, int by)
        {
            var drive = c.Drive;
            if (!Net.PrivateRaid || !drive.Sim) return;
            var flags = m.Byte();
            var boost = m.Byte() / 255f;
            var spray = m.Byte() / 255f;
            var bottle = m.Byte() / 255f;
            var spec = (PowerSpec)(flags & 3);
            if (spec != PowerSpec.Club && spec != PowerSpec.Stage2) spec = PowerSpec.Classic;
            if (spec == PowerSpec.Club && !Net.ClubDriver(by)) return;
            drive.Coachwork.Lights = (flags & 4) != 0;
            drive.ObserveRedline(spec, sits && (flags & 128) != 0, (flags & 8) != 0,
                Mathf.Min((flags >> 4) & 7, 6) - 1, boost, spray, bottle);
        }
    }
}
