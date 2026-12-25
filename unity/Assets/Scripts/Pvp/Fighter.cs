using UnityEngine;

namespace DeadSix
{
    /// <summary>One of the spots in a match, and how whoever is in it is doing. A mode that has to remember more makes its own kind.</summary>
    public class Fighter
    {
        public int id;                  // the player's network id; bots have negative ones
        public string name = "";
        public int team;
        public bool bot;
        public int kills, deaths;
        public bool alive;
        public int life;                // goes up every time anyone comes back, so late news about an old life is ignored
        public string gun = "m4";
        public int flags;               // whatever else a mode wants everybody to know

        public Soldier body;            // what you see of them; null for yourself and the dead
        public Player you;              // only for yourself

        public float lastShot = -99f;   // Time.time when you last heard them fire: they show on the map then

        // only the host keeps these
        public float health, sinceHurt = 99f, backIn = 1f, shield;

        public Vector3 At => you ? you.transform.position : body ? body.transform.position : Vector3.zero;
        public Vector3 Chest => you ? you.transform.position + Vector3.up * Mathf.Lerp(1.25f, 0.8f, you.move.crouch) : body ? body.Chest : Vector3.zero;
        public float Speed => you ? you.move.Speed : body ? body.now.speed : 0f;
        public bool Here => you || body;

        public virtual void Put(Msg m) =>
            m.Put(id).Put(name).Put((byte)team).Put(bot).Put((ushort)kills).Put((ushort)deaths).Put(alive).Put(life).Put(gun).Put(flags);

        public virtual void Read(Msg m)
        {
            id = m.Int();
            name = m.Text();
            team = m.Byte();
            bot = m.Bool();
            kills = m.Short();
            deaths = m.Short();
            alive = m.Bool();
            life = m.Int();
            gun = PvpGame.Known(m.Text());
            flags = m.Int();
        }
    }
}
