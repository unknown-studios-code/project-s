namespace ProjectS.Client.UI.Debug
{
    /// <summary>The forged request panel as its presenter sees it: one line of status text.</summary>
    internal interface IForgedRequestView
    {
        public void ShowStatus(string text);
    }
}
