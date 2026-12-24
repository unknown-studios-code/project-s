namespace ProjectS.Client.Bots
{
    /// <summary>
    /// How a client started with <c>-bot</c> plays, read from its command line. These are load-test tool values, not
    /// server config, so their defaults live here. The default value is a client that is not a bot.
    /// </summary>
    internal readonly struct BotSettings
    {
        /// <summary>The seed when the command line names none; the load-test launcher gives each bot its own.</summary>
        public const int DefaultSeed = 1;

        /// <summary>Five decisions a second at 30 ticks per second.</summary>
        public const int DefaultDecisionTicks = 6;

        public const float DefaultEngageMeters = 15f;

        /// <summary>
        /// The basic attack's hitbox is centered 2 m ahead of the attacker with a 1 m radius (server config), so a
        /// target closer than 2.5 m stands inside it.
        /// </summary>
        public const float DefaultReachMeters = 2.5f;

        public const float DefaultDodgeChance = 0.05f;

        /// <summary>Bots stay on the ground unless asked, so load tests stay comparable with the earlier ones.</summary>
        public const float DefaultJumpChance = 0f;

        public const float DefaultWanderMeters = 20f;

        public BotSettings(
            bool isEnabled,
            int seed,
            int decisionTicks,
            float engageMeters,
            float reachMeters,
            float dodgeChance,
            float jumpChance,
            float wanderMeters
        )
        {
            IsEnabled = isEnabled;
            Seed = seed;
            DecisionTicks = decisionTicks;
            EngageMeters = engageMeters;
            ReachMeters = reachMeters;
            DodgeChance = dodgeChance;
            JumpChance = jumpChance;
            WanderMeters = wanderMeters;
        }

        /// <summary>Gets whether the client is a bot, driven by a <see cref="BotBrain"/> instead of a player.</summary>
        public bool IsEnabled { get; }

        /// <summary>Gets the seed of the bot's random choices and of the ticks it decides on. Not negative.</summary>
        public int Seed { get; }

        /// <summary>Gets the ticks from one decision to the next. At least 1.</summary>
        public int DecisionTicks { get; }

        /// <summary>
        /// Gets how near another character must be, in meters, for the bot to go after it instead of wandering.
        /// </summary>
        public float EngageMeters { get; }

        /// <summary>Gets how near its target must be, in meters, for the bot to stop and attack it.</summary>
        public float ReachMeters { get; }

        /// <summary>Gets the chance, from 0 to 1, that a decision with nothing else to do dodges.</summary>
        public float DodgeChance { get; }

        /// <summary>Gets the chance, from 0 to 1, that a decision with nothing else to do jumps.</summary>
        public float JumpChance { get; }

        /// <summary>
        /// Gets the radius around the arena's center, in meters, that a bot with nobody near wanders in.
        /// </summary>
        public float WanderMeters { get; }
    }
}
