using System.Collections.Generic;
using ProjectS.Server.Core;

namespace ProjectS.Server.Metrics
{
    /// <summary>
    /// Counts each refused request by its type and reason for the metrics, then passes it to the logger it wraps. The
    /// character and the tick go to the log only. A pair seen for the first time adds a series; every later rejection
    /// of the pair only adds to its count. Runs on the game thread.
    /// </summary>
    internal sealed class MetricsRejectionLogger : IRejectionLogger
    {
        private readonly IRejectionLogger _inner;
        private readonly Dictionary<(string RequestType, string Reason), int> _seriesIndexes = new();
        private readonly List<RejectionSeries> _series = new();

        /// <param name="inner">The logger every rejection is passed to after it is counted.</param>
        public MetricsRejectionLogger(IRejectionLogger inner)
        {
            _inner = inner;
        }

        public void LogRejection(RequestRejection rejection)
        {
            (string, string) key = (rejection.RequestType, rejection.Reason);

            if (_seriesIndexes.TryGetValue(key, out int index))
            {
                RejectionSeries series = _series[index];
                _series[index] = new RejectionSeries(series.RequestType, series.Reason, series.Count + 1);
            }
            else
            {
                _seriesIndexes.Add(key, _series.Count);
                _series.Add(new RejectionSeries(rejection.RequestType, rejection.Reason, 1));
            }

            _inner.LogRejection(rejection);
        }

        /// <summary>
        /// Replaces the content of <paramref name="destination"/> with every series, in the order each first appeared.
        /// Allocates nothing once the list has room for them all.
        /// </summary>
        public void CopySeriesTo(List<RejectionSeries> destination)
        {
            destination.Clear();
            for (int i = 0; i < _series.Count; i++)
            {
                destination.Add(_series[i]);
            }
        }
    }
}
