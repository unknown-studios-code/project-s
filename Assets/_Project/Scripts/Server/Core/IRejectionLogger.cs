namespace ProjectS.Server.Core
{
    /// <summary>Records each request the server refuses, one call per rejection, repeats included.</summary>
    internal interface IRejectionLogger
    {
        public void LogRejection(RequestRejection rejection);
    }
}
