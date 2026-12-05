namespace ProjectS.Server.Core
{
    /// <summary>Records each request the server refuses, one entry per rejection.</summary>
    internal interface IRejectionLogger
    {
        public void LogRejection(RequestRejection rejection);
    }
}
