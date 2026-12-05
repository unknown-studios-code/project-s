using System;
using UnityEngine;

namespace ProjectS.Server.Configuration
{
    /// <summary>The Network section: how the server listens and how many players it accepts.</summary>
    [Serializable]
    internal struct NetworkConfig
    {
        [Tooltip("UDP port Tugboat listens on. 1 to 65535.")]
        public int Port;

        [Tooltip("Connections the server accepts at once; the next one is refused. At least 1.")]
        public int MaximumClients;

        public LatencySimulationConfig LatencySimulation;
    }
}
