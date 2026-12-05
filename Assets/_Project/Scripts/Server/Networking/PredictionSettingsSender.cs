using FishNet.Connection;
using FishNet.Managing.Server;
using ProjectS.Shared.Networking;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Server.Networking
{
    /// <summary>
    /// Sends a client the server-config values its prediction and presentation need, once per connection, before
    /// its character spawns, so the client never predicts with values the server does not use.
    /// </summary>
    internal sealed class PredictionSettingsSender
    {
        private readonly ServerManager _serverManager;
        private readonly PredictionSettingsBroadcast _broadcast;

        public PredictionSettingsSender(
            ServerManager serverManager,
            MovementSettings movement,
            AttackTimings attack,
            DodgeDefinition dodge
        )
        {
            _serverManager = serverManager;
            _broadcast = new PredictionSettingsBroadcast(movement, attack, dodge);
        }

        public void SendTo(NetworkConnection connection)
        {
            _serverManager.Broadcast(connection, _broadcast);
        }
    }
}
