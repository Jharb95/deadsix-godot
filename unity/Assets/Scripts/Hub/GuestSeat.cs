using UnityEngine;

namespace DeadSix
{
    /// <summary>A computer player sits here when the game starts, facing along the blue arrow. It stands on the floor under the seat. Move, copy or delete it as you like.</summary>
    public class GuestSeat : MonoBehaviour
    {
        [Tooltip("How high the seat is, in metres")] public float seat = 0.76f;
        [Tooltip("How high the edge is that their hands lie on")] public float edge = 1.13f;
        [Tooltip("How far in front of them that edge is")] public float away = 0.40f;
        [Tooltip("How high their feet rest: 0 is the floor")] public float feet = 0.24f;
    }
}
