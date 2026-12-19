using System;

namespace ProjectS.Server.Configuration
{
    /// <summary>
    /// The server config file, one field per section. <see cref="UnityEngine.JsonUtility"/> matches JSON keys to
    /// field names, so each key in ServerConfig.json is spelled like its field here.
    /// </summary>
    [Serializable]
    internal struct ServerConfig
    {
        public NetworkConfig Network;

        public MovementConfig Movement;

        public CombatConfig Combat;

        public MetricsConfig Metrics;
    }
}
