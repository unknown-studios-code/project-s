using System;
using UnityEngine;

namespace ProjectS.Server.Configuration
{
    /// <summary>
    /// The Metrics section: whether the server serves its metrics on 127.0.0.1 for the local agent that scrapes them,
    /// on which port, and over how long a window the longest tick is kept.
    /// </summary>
    [Serializable]
    internal struct MetricsConfig
    {
        [Tooltip(
            "True to serve GET /metrics on 127.0.0.1 for the local scraping agent. The tick is measured either way."
        )]
        public bool IsEnabled;

        [Tooltip("TCP port of the metrics endpoint on 127.0.0.1. 1 to 65535; 9464 by default.")]
        public int Port;

        [Tooltip("Window the longest tick is kept over, in seconds. At least 1; 5, the scrape interval, by default.")]
        public int MaxWindowSeconds;
    }
}
