namespace ProjectS.Client.UI.Debug
{
    /// <summary>The network debug overlay as its presenter sees it: three lines of text.</summary>
    internal interface INetworkDebugView
    {
        public void ShowConnectionState(string text);

        public void ShowRoundTripTime(string text);

        public void ShowTick(string text);
    }
}
