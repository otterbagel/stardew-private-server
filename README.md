# Private Server (Stardew Valley Multiplayer Mod)

## What is this?

Private Server is a pair of mods used to protect a multiplayer farm with a password, which any players who wish to connect to that farm must have. In a dedicated server setup, friend-based connections (ie. through Steam or GOG) as well as invite codes may not be available. Only IP connections may be available, which leaves the server open to abuse if anyone manages to find the IP address at which the farm is being hosted.

## How does it work?

This repo contains two separate mods:

* **PrivateServerHost** - Meant to be used by the setup of the host running the dedicated farm server.
* **PrivateServerClient** - Meant to be used by any players who want to connect to a farm protected by a password.

When a non-host player connects to a multiplayer farm, the PrivateServerHost mod running on the host game will detect that, and set up a challenge message which is sent via SMAPI to the connecting player.

The connecting player, with the PrivateServerClient mod installed, will receive this message and respond to the host with the password for the farm which they are connecting to.

If the host game does not receive a correct response to the request message containing the correct password for the farm, they will automatically be kicked from the server after a configurable amount of time _(default is 5 seconds)_.


## Configuration

### PrivateServerHost

A _config.json_ file can be created within the mod folder to define the passwords for multiple farms. Here is an example configuration:

```json
{
  "KickDelayMs": 2000,
  "Keys": {
    "My First Farm": "<some password>",
    "Another Farm": "<some password>"
  }
}
```

The properties of this configuration are:

* `KickDelayMs` - _integer_: The amount of time to wait after a client connects before they are automatically kicked.
* `Keys` - _key/values_: A key/value collection defining the passwords for the farms hosted by the host. For each entry, the key is the display name of the farm (including the "Farm" suffix), and the value is the password that the player must have in order to stay connected.

Note that if the host is hosting a farm and an entry for that farm does not exist in the `Keys` collection, then that farm will _not_ be protected, and by default, anybody will be able to connect to it assuming it's being hosted in IP mode.

### PrivateServerClient

A _config.json_ file can be created within the mod folder to include the passwords for multiple farms. Here is an example configuration:

```json
{
  "Keys": {
    "My First Farm": "<some password>",
    "Another Farm": "<some password>"
  }
}
```

The properties of this configuration are:

* `Keys` - _key/values_: A key/value collection containing the passwords for various multiplayer farms. For each entry, the key is the display name of the farm (including the "Farm" suffix), and the value is the password defined by the host for that farm.
