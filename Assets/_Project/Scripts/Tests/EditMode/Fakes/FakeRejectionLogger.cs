using System.Collections.Generic;
using ProjectS.Server.Core;

namespace ProjectS.Tests.EditMode.Fakes
{
    /// <summary>Records every rejection a server handler logs, in order, for the test to read.</summary>
    internal sealed class FakeRejectionLogger : IRejectionLogger
    {
        private readonly List<RequestRejection> _rejections = new();

        public IReadOnlyList<RequestRejection> Rejections => _rejections;

        public void LogRejection(RequestRejection rejection)
        {
            _rejections.Add(rejection);
        }
    }
}
