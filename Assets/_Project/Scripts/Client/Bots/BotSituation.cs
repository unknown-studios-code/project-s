using System.Collections.Generic;
using ProjectS.Simulation.Characters;
using UnityEngine;

namespace ProjectS.Client.Bots
{
    /// <summary>
    /// What a bot's client sees on one of its decision ticks. Positions are on the ground plane, in meters.
    /// </summary>
    internal readonly struct BotSituation
    {
        public BotSituation(uint tick, Vector2 position, MovementPhase phase, int health, IReadOnlyList<Vector2> others)
        {
            Tick = tick;
            Phase = phase;
            Position = position;
            Health = health;
            Others = others;
        }

        /// <summary>Gets the client's local tick, the one its combat checks count in.</summary>
        public uint Tick { get; }

        /// <summary>Gets where the bot's own character stands (x along world X, y along world Z).</summary>
        public Vector2 Position { get; }

        /// <summary>Gets how the bot's own body moves, which decides whether it may dodge or jump.</summary>
        public MovementPhase Phase { get; }

        /// <summary>Gets the bot's health as its client last received it, in hit points.</summary>
        public int Health { get; }

        /// <summary>Gets where every other living character stands.</summary>
        public IReadOnlyList<Vector2> Others { get; }
    }
}
