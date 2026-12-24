using ProjectS.Shared.Characters;

namespace ProjectS.Server.Core
{
    /// <summary>
    /// One request the server refused: who sent it, what it was, why and when. Characters are named by ID only,
    /// never by name (unity-architecture Rule 14).
    /// </summary>
    internal readonly struct RequestRejection
    {
        public RequestRejection(
            CharacterId character,
            string requestType,
            string reason,
            uint tick,
            bool isRepeat = false
        )
        {
            Character = character;
            RequestType = requestType;
            Reason = reason;
            Tick = tick;
            IsRepeat = isRepeat;
        }

        /// <summary>Gets the character the request acted for.</summary>
        public CharacterId Character { get; }

        /// <summary>Gets the name of the request's type, such as MoveRequest.</summary>
        public string RequestType { get; }

        /// <summary>Gets why the request was refused, as the name of its rejection reason.</summary>
        public string Reason { get; }

        /// <summary>Gets the server tick the request was refused on.</summary>
        public uint Tick { get; }

        /// <summary>Gets whether the log already names this refusal: a repeat counts in the metrics and gets no line.</summary>
        public bool IsRepeat { get; }
    }
}
