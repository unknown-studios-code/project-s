using System;
using UnityEngine;

namespace ProjectS.Server.Core
{
    /// <summary>Writes each refused request to the server's log as one warning line, and leaves out the repeats.</summary>
    internal sealed class ConsoleRejectionLogger : IRejectionLogger
    {
        public void LogRejection(RequestRejection rejection)
        {
            if (rejection.IsRepeat)
            {
                return;
            }

            Debug.LogWarning(
                FormattableString.Invariant(
                    $"Rejected {rejection.RequestType} for character {rejection.Character} at tick {rejection.Tick}: {rejection.Reason}."
                )
            );
        }
    }
}
