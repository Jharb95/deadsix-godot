using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Sprinting with a pistol, as you see it yourself: low in the middle of the view, the muzzle slanted up and to the left, pumping along with the arm.
    /// Every stride it goes from right and close to left and further out, and it rises at both ends. Measured in Modern Warfare 2 (2009).
    /// </summary>
    public static class PistolRun
    {
        static readonly Vector3 at = new Vector3(0.13f, -0.255f, -0.37f), turn = new Vector3(0.62f, 0.62f, 0.12f);
        static readonly Vector3 pumps = new Vector3(0.045f, -0.012f, 0.035f), pumpTurns = new Vector3(-0.08f, -0.13f, -0.08f);
        const float Rises = 0.020f;

        /// <summary>Where the gun is, seen from the eyes, and how it's turned (radians).</summary>
        /// <param name="stride">radians: two steps are one full turn. The pistol is furthest ahead at three quarters.</param>
        public static void At(float stride, out Vector3 where, out Vector3 turned)
        {
            var side = Mathf.Sin(stride);
            where = at + pumps * side + new Vector3(0, -Rises * Mathf.Cos(stride * 2f), 0);
            turned = turn + pumpTurns * side;
        }
    }
}
