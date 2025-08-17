namespace PrivateServerHost
{
    public sealed class ModConfig
    {
        public const int DefaultKickDelayMs = 5000;

        public int KickDelayMs { get; set; } = DefaultKickDelayMs;
        public Dictionary<string, string> Keys { get; set; } = new Dictionary<string, string>();
    }
}
