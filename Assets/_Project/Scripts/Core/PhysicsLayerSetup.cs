using UnityEngine;

namespace DeadFrequency.Core
{
    /// <summary>
    /// Configures the collision matrix at startup.
    /// Players never collide with each other or with zombies: those are moved by the server (and seen
    /// interpolated in the past on clients), so colliding with them would make client-side prediction
    /// diverge. Players only collide with static obstacles, which are identical on every machine.
    /// </summary>
    public static class PhysicsLayerSetup
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Configure()
        {
            Physics.IgnoreLayerCollision(GameConstants.Layers.Player, GameConstants.Layers.Player, true);
            Physics.IgnoreLayerCollision(GameConstants.Layers.Player, GameConstants.Layers.Zombie, true);
            Physics.IgnoreLayerCollision(GameConstants.Layers.Player, GameConstants.Layers.Item, true);
        }
    }
}
