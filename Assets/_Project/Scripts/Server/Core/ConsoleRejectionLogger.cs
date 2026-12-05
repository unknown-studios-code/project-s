using System;
using UnityEngine;

namespace ProjectS.Server.Core
{
    /// <summary>Writes each refused request to the server's log as one warning line.</summary>
    internal sealed class ConsoleRejectionLogger : IRejectionLogger
    {
        public void LogRejection(RequestRejection rejection)
        {
            Debug.LogWarning(
                FormattableString.Invariant(
                    $"Rejected {rejection.RequestType} for character {rejection.Character} at tick {rejection.Tick}: {rejection.Reason}."
                )
            );
        }
    }
}
