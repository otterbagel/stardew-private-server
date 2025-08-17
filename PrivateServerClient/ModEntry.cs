using StardewModdingAPI;
using StardewModdingAPI.Events;

namespace PrivateServerClient
{
    /// <summary>The mod entry point.</summary>
    internal sealed class ModEntry : Mod
    {
        const string MessageTypeKeyRequest = "PrivateServerKeyRequest";
        const string MessageTypeKeyResponse = "PrivateServerKeyResponse";

        const string HostModId = "bagel.sv.privateserver.host";

        Dictionary<string, string>? FarmKeys
        {
            get
            {
                try
                {
                    var config = Helper.ReadConfig<ModConfig>();
                    return config?.Keys;
                }
                catch { }
                return null;
            }
        }

        /*********
        ** Public methods
        *********/
        /// <summary>The mod entry point, called after the mod is first loaded.</summary>
        /// <param name="helper">Provides simplified APIs for writing mods.</param>
        public override void Entry(IModHelper helper)
        {
            helper.Events.Multiplayer.ModMessageReceived -= Multiplayer_ModMessageReceived;
            helper.Events.Multiplayer.ModMessageReceived += Multiplayer_ModMessageReceived;
        }

        private void Multiplayer_ModMessageReceived(object? sender, ModMessageReceivedEventArgs e)
        {
            // Discard messages not sent from the PrivateServerClient mod and don't match the MessageTypeKeyRequest type
            if (e.FromModID != HostModId || e.Type != MessageTypeKeyRequest)
            {
                return;
            }

            KeyRequestMessage? request = null;
            try
            {
                request = e.ReadAs<KeyRequestMessage>();
            }
            catch { }
            if (request == null)
            {
                Monitor.Log($"Received unparseable {MessageTypeKeyRequest} message from host ID {e.FromPlayerID}", LogLevel.Warn);
                return;
            }

            if (request.FarmName == null)
            {
                Monitor.Log($"Received {MessageTypeKeyRequest} message from peer {e.FromPlayerID}, but did not include farm name", LogLevel.Warn);
                return;
            }

            if (request.Guid is not Guid guid)
            {
                Monitor.Log($"Received {MessageTypeKeyRequest} message from peer {e.FromPlayerID}, but did not include GUID", LogLevel.Warn);
                return;
            }

            // If the current farm does not have a key, discard message
            string? farmKey = KeyForFarm(request.FarmName);
            if (farmKey == null)
            {
                Monitor.Log($"Received {MessageTypeKeyRequest} message from peer {e.FromPlayerID} for farm \"{request.FarmName}\", but a key was not found for it", LogLevel.Warn);
                return;
            }

            Monitor.Log($"Sending {MessageTypeKeyResponse} message to peer {e.FromPlayerID} for farm \"{request.FarmName}\"", LogLevel.Debug);
            var response = new KeyResponseMessage(guid, request.FarmName, farmKey);
            Helper.Multiplayer.SendMessage(
                response,
                MessageTypeKeyResponse,
                new[] { HostModId },
                new[] { e.FromPlayerID });
        }

        private string? KeyForFarm(string farmName)
        {
            string? farmKey = null;
            try
            {
                farmKey = FarmKeys?[farmName];
            }
            catch { }
            if (string.IsNullOrWhiteSpace(farmKey))
            {
                return null;
            }
            return farmKey;
        }
    }
}
