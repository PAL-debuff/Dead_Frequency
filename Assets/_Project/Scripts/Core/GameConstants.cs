namespace DeadFrequency.Core
{
    /// <summary>
    /// Project-wide constants. Anything that both server and client must agree on lives here.
    /// </summary>
    public static class GameConstants
    {
        /// <summary>Sent in the connection payload; the server rejects clients with a different version.</summary>
        public const string GameVersion = "0.1.0";

        public const string GameTitle = "DEAD FREQUENCY";
        public const int MaxPlayers = 4;
        public const ushort DefaultPort = 7777;
        public const string DefaultAddress = "127.0.0.1";

        /// <summary>Network tick rate (Hz). Simulation and input sampling both run on this tick.</summary>
        public const uint TickRate = 30;

        /// <summary>How long the server keeps a disconnected player's progress for reconnection.</summary>
        public const float ReconnectGraceSeconds = 90f;
        /// <summary>Solo games listen on loopback only, on their own port so they never clash with a LAN host.</summary>
        public const ushort SoloPort = 7790;

        public const int MaxPlayerNameLength = 16;

        public static class Scenes
        {
            public const string MainMenu = "MainMenu";
            public const string Lobby = "Lobby";
            public const string Game = "Game";
        }

        public static class Layers
        {
            public const int Ground = 6;
            public const int Obstacle = 7;
            public const int Player = 8;
            public const int Zombie = 9;
            public const int Item = 10;
        }
    }
}
