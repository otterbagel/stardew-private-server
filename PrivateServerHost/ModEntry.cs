using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace PrivateServerHost
{
    /// <summary>The mod entry point.</summary>
    internal sealed class ModEntry : Mod
    {
        private class PendingPeer
        {
            public Guid Guid { get; set; }
            public DateTime ConnectedAt { get; set; }
        }

        const string MessageTypeKeyRequest = "PrivateServerKeyRequest";
        const string MessageTypeKeyResponse = "PrivateServerKeyResponse";

        const string ClientModId = "bagel.sv.privateserver.client";
        TimeSpan KickDelay
        {
            get
            {
                int kickDelayMs;
                try
                {
                    var config = Helper.ReadConfig<ModConfig>();
                    kickDelayMs = config?.KickDelayMs ?? ModConfig.DefaultKickDelayMs;
                }
                catch {
                    kickDelayMs = ModConfig.DefaultKickDelayMs;
                }
                return TimeSpan.FromMilliseconds(kickDelayMs);
            }
        }

        static string? FarmName => Game1.getFarm()?.DisplayName;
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

        readonly Dictionary<long, PendingPeer> pendingPeers = new();

        /*********
        ** Public methods
        *********/
        /// <summary>The mod entry point, called after the mod is first loaded.</summary>
        /// <param name="helper">Provides simplified APIs for writing mods.</param>
        public override void Entry(IModHelper helper)
        {
            // Set up event handler for when a peer connects to the server
            helper.Events.Multiplayer.PeerConnected -= Multiplayer_PeerConnected;
            helper.Events.Multiplayer.PeerConnected += Multiplayer_PeerConnected;

            // Set up event handler for mod messages sent by a peer
            helper.Events.Multiplayer.ModMessageReceived -= Multiplayer_ModMessageReceived;
            helper.Events.Multiplayer.ModMessageReceived += Multiplayer_ModMessageReceived;

            // Set up event handler for the game's one second timer
            helper.Events.GameLoop.OneSecondUpdateTicked -= GameLoop_OneSecondUpdateTicked;
            helper.Events.GameLoop.OneSecondUpdateTicked += GameLoop_OneSecondUpdateTicked;
        }

        private void GameLoop_OneSecondUpdateTicked(object? sender, OneSecondUpdateTickedEventArgs e)
        {
            // If a file has not been loaded, and this is not the host of a multiplayer session, return
            if (!Context.IsWorldReady
                || !Context.IsMultiplayer
                || !Context.IsMainPlayer)
            {
                return;
            }

            var kickDelay = KickDelay;
            var kickedPeers = new List<long>();

            // Loop through pending peers
            foreach (var pending in pendingPeers)
            {
                // Check to see if they've exceeded
                var timeSinceConnection = DateTime.UtcNow - pending.Value.ConnectedAt;
                if (timeSinceConnection > kickDelay)
                {
                    Monitor.Log($"No correct key response from peer {pending.Key} for {timeSinceConnection.TotalMilliseconds} ms, kicking", LogLevel.Warn);
                    KickPeer(pending.Key);
                    kickedPeers.Add(pending.Key);
                }
            }

            // Loop through the list of kicked peers to remove them from the pending list
            foreach (var kicked in kickedPeers)
            {
                if (pendingPeers.ContainsKey(kicked))
                {
                    pendingPeers.Remove(kicked);
                }
            }
        }

        private void Multiplayer_ModMessageReceived(object? sender, ModMessageReceivedEventArgs e)
        {
            // Discard messages not sent from the PrivateServerClient mod and don't match the MessageTypeKeyResponse type
            if (e.FromModID != ClientModId || e.Type != MessageTypeKeyResponse)
            {
                return;
            }

            // If sender is not pending, discard message
            if (!pendingPeers.ContainsKey(e.FromPlayerID))
            {
                return;
            }

            // Cannot get farm name, so just discard message
            if (FarmName == null)
            {
                Monitor.Log($"Received {MessageTypeKeyResponse} message from peer {e.FromPlayerID}, but could not get current farm name", LogLevel.Warn);
                return;
            }

            // If the current farm does not have a key, discard message
            string? farmKey = KeyForFarm(FarmName);
            if (farmKey == null)
            {
                Monitor.Log($"Received {MessageTypeKeyResponse} message from peer {e.FromPlayerID}, but current farm is not protected by a key", LogLevel.Debug);
                return;
            }

            // If the message is not a correct key message, discard
            if (!MessageIsCorrectClientKey(e, farmKey))
            {
                Monitor.Log($"Received incorrect key from peer {e.FromPlayerID} for farm \"{FarmName}\"", LogLevel.Debug);
                return;
            }

            // Received message approves peer, approve peer by removing them from the approval list
            Monitor.Log($"Received correct key from peer {e.FromPlayerID}", LogLevel.Debug);
            pendingPeers.Remove(e.FromPlayerID);
        }

        private void Multiplayer_PeerConnected(object? sender, PeerConnectedEventArgs e)
        {
            // If not hosting in multiplayer, do nothing
            if (!Context.IsMultiplayer || !Context.IsMainPlayer)
            {
                return;
            }

            // If the connecting peer is the host, for some reason, do nothing
            if (e.Peer.IsHost)
            {
                Monitor.Log($"Peer with ID {e.Peer.PlayerID} is host, so not requesting farm key", LogLevel.Debug);
                return;
            }

            // If the connecting peer is already pending, just return
            if (pendingPeers.ContainsKey(e.Peer.PlayerID))
            {
                Monitor.Log($"Peer with ID {e.Peer.PlayerID} already pending", LogLevel.Debug);
                return;
            }

            // Cannot get farm name, so just discard message
            if (FarmName == null)
            {
                Monitor.Log("Peer connected, but could not get current farm name", LogLevel.Warn);
                return;
            }

            // If this farm is not protected by a key, just ignore
            if (KeyForFarm(FarmName) == null)
            {
                Monitor.Log($"Farm \"{FarmName}\" is not protected by a key", LogLevel.Debug);
                return;
            }

            // Check to see if they even have the PrivateServerClient mod, and if they don't, auto-kick them
            if (e.Peer.GetMod(ClientModId) == null)
            {
                Monitor.Log($"Farm is protected by key, but peer with ID {e.Peer.PlayerID} does not have the {ClientModId} mod, so kicking", LogLevel.Debug);
                KickPeer(e.Peer.PlayerID);
                return;
            }
            
            // Add peer to pending peers and send request message
            Monitor.Log($"Peer with player ID {e.Peer.PlayerID} connected, pending key message", LogLevel.Debug);
            var peerGuid = Guid.NewGuid();
            pendingPeers.Add(e.Peer.PlayerID, new ()
            {
                Guid = peerGuid,
                ConnectedAt = DateTime.UtcNow,
            });
            Helper.Multiplayer.SendMessage(
                new KeyRequestMessage(peerGuid, FarmName),
                MessageTypeKeyRequest,
                new[] { ClientModId },
                new[] { e.Peer.PlayerID });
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

        // Checks the received event message and returns true if the key matches the expected farm key
        private bool MessageIsCorrectClientKey(ModMessageReceivedEventArgs e, string farmKey)
        {
            // Get pending peer for the incoming message's sender
            PendingPeer pending;
            try
            {
                pending = pendingPeers[e.FromPlayerID];
            } catch
            {
                return false;
            }

            // Attempt to parse the incoming message as a KeyResponseMessage
            KeyResponseMessage? response = null;
            try
            {
                response = e.ReadAs<KeyResponseMessage>();
            } catch { }
            if (response == null)
            {
                Monitor.Log($"Received unparseable {MessageTypeKeyResponse} message", LogLevel.Warn);
                return false;
            }

            // If the GUIDs mismatch, return false
            if (pending.Guid != response.Guid)
            {
                Monitor.Log($"Received {MessageTypeKeyResponse} message from peer {e.FromPlayerID} but GUIDs are mismatched", LogLevel.Warn);
                return false;
            }

            // If the farm names mismatch, return false
            if (FarmName != response.FarmName)
            {
                Monitor.Log($"Received {MessageTypeKeyResponse} message from peer {e.FromPlayerID} but farm names are mismatched", LogLevel.Warn);
                return false;
            }

            // Return true if the key is correct
            return farmKey == response.Key;
        }

        private void KickPeer(long playerID)
        {
            // If the player is no longer connected, just ignore
            if (Helper.Multiplayer.GetConnectedPlayer(playerID) == null)
            {
                return;
            }

            // Kick the player
            Monitor.Log($"Kicking peer with player ID {playerID}", LogLevel.Info);
            Game1.server.kick(playerID);
        }
    }
}
