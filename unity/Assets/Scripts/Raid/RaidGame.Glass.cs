using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Windows that are shot out are the same for everybody in the raid. Whoever's bullet it was says so (the host for the bots), and
    /// somebody who comes in later is told which panes are cracked or gone. A pane is known by where its middle is. See World/Pane.cs.
    /// </summary>
    public partial class RaidGame
    {
        void ListenForGlass()
        {
            Net.FromAnyone("glass", (by, m) => HearGlass(m.Vector(), m.Byte(), m.Vector(), m.Vector(), false));
            Pane.Told = p => Net.Send(new Msg("glass").Put(p.Middle).Put((byte)p.state).Put(p.crackedAt).Put(p.way));
        }

        /// <summary>atOnce: it happened before you came, so there's nothing to hear and no shards fly.</summary>
        void HearGlass(Vector3 middle, int state, Vector3 crackedAt, Vector3 way, bool atOnce)
        {
            var pane = CityMap.Now ? CityMap.Now.PaneAt(middle) : null;
            if (!pane)
                return;                                 // their city isn't quite ours: somebody moved furniture
            if (state == Pane.Cracked)
                pane.Crack(crackedAt, way, atOnce);
            else if (state == Pane.Gone)
                pane.Shatter(way, atOnce);
        }

        void PutGlass(Msg m)
        {
            var changed = CityMap.Now.panes.FindAll(p => p.state != Pane.Whole);
            m.Put((ushort)changed.Count);
            foreach (var p in changed)
                m.Put(p.Middle).Put((byte)p.state).Put(p.crackedAt);
        }

        void ReadGlass(Msg m)
        {
            for (var left = (int)m.Short(); left > 0; left--)
                HearGlass(m.Vector(), m.Byte(), m.Vector(), Vector3.forward, true);
        }
    }
}
