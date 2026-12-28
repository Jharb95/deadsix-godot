using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// An easter egg: shoot each of the two windows over the bank's sign four times, in any order, and fireworks write WHALE over the
    /// bank. Everybody in the raid sees them. Afterwards it can be done again.
    /// </summary>
    public partial class RaidGame
    {
        public const int WindowShots = 4;

        readonly int[] windowShots = new int[2];        // the left window, the right one
        readonly int[] windowFrame = { -1, -1 };        // when that was: all the pellets of a shotgun are one shot

        void ListenForWhale() => Net.FromAnyone("whale", (by, m) => Whale());

        void ShotAtWindow(Vector3 at)
        {
            var bank = CityMap.Now ? CityMap.Now.bank : null;
            var side = bank && !Fireworks.Now ? bank.WindowAt(at) : 0;
            if (side == 0)
                return;
            var i = side < 0 ? 0 : 1;
            if (windowFrame[i] == Time.frameCount)
                return;
            windowFrame[i] = Time.frameCount;
            windowShots[i]++;
            if (windowShots[0] >= WindowShots && windowShots[1] >= WindowShots)
                Tell(new Msg("whale"));
        }

        void Whale()
        {
            windowShots[0] = windowShots[1] = 0;
            if (CityMap.Now && CityMap.Now.bank)
                Fireworks.Show(CityMap.Now.bank);
        }
    }
}
