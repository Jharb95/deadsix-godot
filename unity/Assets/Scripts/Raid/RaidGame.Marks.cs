using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DeadSix
{
    /// <summary>
    /// Waypoints, like in ROB RUN: everybody in a squad has a color of their own, and puts one waypoint in that color on the big
    /// map. The whole squad sees it: on both maps, and in the city itself (Waypoints.cs). Computer players don't place any.
    /// </summary>
    public partial class RaidGame
    {
        // not red, green or blue: those are for the wounded, the exits and the police
        static readonly Color[] mates = { new Color(1f, 0.56f, 0.2f), new Color(0.76f, 0.36f, 1f), new Color(0.25f, 0.9f, 0.85f), new Color(1f, 0.87f, 0.25f), new Color(1f, 0.5f, 0.75f) };

        readonly Dictionary<int, Vector3> marks = new Dictionary<int, Vector3>();      // by whose they are

        /// <summary>The color of somebody in your squad, the same on everybody's screen: it goes by their place in it.</summary>
        public Color MateColor(Fighter f)
        {
            var place = f.team == Cops ? 1 : 0;             // alarms are orange, so no cop is
            foreach (var o in fighters)
            {
                if (o == f)
                    break;
                if (o.team == f.team)
                    place++;
            }
            return mates[place % mates.Length];
        }

        public override Color NameColor(Fighter f) => Me != null && f.team == Me.team ? MateColor(f) : base.NameColor(f);

        /// <summary>The waypoints you can see: those of your own squad.</summary>
        public IEnumerable<(Fighter who, Vector3 at)> Marks
        {
            get
            {
                if (Me == null)
                    yield break;
                foreach (var f in fighters)
                    if (f.team == Me.team && (f.alive || f.team == Cops) && marks.TryGetValue(f.id, out var at))
                        yield return (f, at);
            }
        }

        public Vector3? MyMark => marks.TryGetValue(Net.MyId, out var at) ? at : (Vector3?)null;

        /// <summary>Puts your waypoint here, at the height of the street. There's only one: the last one goes. null takes it away.</summary>
        public void PlaceMark(Vector3? where)
        {
            if (!Inside)
                return;
            if (where is Vector3 p)
            {
                p.y = CityMap.Now.start.at.y;
                if (NavMesh.SamplePosition(p, out var ground, 12f, NavMesh.AllAreas))
                    p.y = ground.position.y;
                marks[Net.MyId] = p;
            }
            else
                marks.Remove(Net.MyId);
            foreach (var f in fighters)
                if (f != Me && !f.bot && f.team == Me.team)
                    TellMark(f.id);
        }

        void TellMark(int to)
        {
            var mine = MyMark;
            Net.Send(new Msg("waypoint").Put(mine.HasValue).Put(mine ?? Vector3.zero), to);
        }

        void HearMark(int by, Msg m)
        {
            var there = m.Bool();
            var at = m.Vector();
            if (!there)
                marks.Remove(by);
            else if (Mathf.Abs(at.x) < CityMap.Wide && Mathf.Abs(at.y) < CityMap.Wide && Mathf.Abs(at.z) < CityMap.Wide)       // also false for no number at all
            {
                marks[by] = at;
                if (Me != null && Find(by) is Fighter f && f != Me && f.team == Me.team)
                    board.Line($"<color=#{ColorUtility.ToHtmlStringRGB(MateColor(f))}>{f.name}</color> placed a waypoint");
            }
        }

        /// <summary>Somebody comes into the city: their old waypoint is from another raid, and they don't know yours yet.</summary>
        void MarksFor(Fighter f)
        {
            if (f.team != Cops)                             // a cop who's back on duty is still going to the same place
                marks.Remove(f.id);
            if (f != Me && !f.bot && Me != null && f.team == Me.team && MyMark.HasValue)
                TellMark(f.id);
        }
    }
}
