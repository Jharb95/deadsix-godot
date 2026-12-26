using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>Somebody in a raid. What isn't sent is only known by the host.</summary>
    public class Raider : Fighter
    {
        // flags
        public const int Wanted = 1;
        public const int Away = 2;              // not in the city: got out, was arrested, or never came

        public const int Downed = 4;            // on hands and knees: see RaidGame.Down.cs

        /// <summary>Where they were at a moment, for the body cam.</summary>
        public struct Step
        {
            public float when, yaw;
            public Vector3 at;
        }

        public float armor;                     // bots only: people keep their own
        public bool late;                       // a bot that joins the rest of its squad where they are
        public bool wronged;                    // a cop shot them without a reason, and paid for it
        public float told = -99f;               // when a cop last ordered them to stop
        public float bleeds;                    // seconds left on the ground, for bots
        public int downedBy;                    // who did that, and with what
        public string downedWith = "";
        public int jailer;                      // who arrested them, until we know what they were carrying
        public int falls;                       // cops: how often they died in a row, without killing or arresting anybody in between
        public float shotHeard;                 // the last shot of theirs that others have heard
        public readonly List<Step> trail = new List<Step>();

        public bool Is(int flag) => (flags & flag) != 0;
    }
}
