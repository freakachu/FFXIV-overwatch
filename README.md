# overwatch

A Dalamud plugin for the kids' own FFXIV clients, and a small service that stays on the home LAN.

The plugin hides sexual chat that matches a word list the parent can edit, and it hides matching party finder listings. Free company chat stays visible. Battle, system, and duty text stay visible. It does not kick, mute, or report anyone.

It records what the child sends, incoming tells, and party chat (including cross-world party), using the original text. It also records gil changes the client already shows. Market board buys are labeled. Repairs, teleports, and trades stay unlabeled wallet changes. A local spool only covers a network blip. The copy you read is on the home server.

The dashboard flags a hidden message only when it was a tell, party chat (including cross-world party), say, or linkshell. Shout, yell, alliance, Novice Network, and party finder listings are not flagged.

Session time, zone, duty, party roster, trade partners, friends, and linkshell joins are not part of this plugin.

## Install the plugin

Dalamud's plugin installer can load this repository. On each child's client:

1. In game, run `/xlsettings`.
2. Open the Experimental tab.
3. Under Custom Plugin Repositories, paste this address and click +:

   `https://raw.githubusercontent.com/freakachu/FFXIV-overwatch/main/pluginmaster.json`

4. Save and close.
5. Run `/xlplugins`, find overwatch, and install it.

Install it only on the kids' own clients.

You can also build it and load it as a dev plugin. Install the .NET 10 SDK. The build uses the Dalamud libraries XIVLauncher already installed: `%AppData%\XIVLauncher\addon\Hooks\dev` on Windows, `~/.xlcore/dalamud/Hooks/dev` on Linux, or the folder in `DALAMUD_HOME`. From this repository:

```
dotnet build src/ChildSafety/ChildSafety.csproj -c Release
```

Copy the built `ChildSafety.dll`, `ChildSafety.Core.dll`, and `ChildSafety.json` into `%AppData%\XIVLauncher\devPlugins\ChildSafety\`. Use the json from the build output. In `/xlplugins`, enable overwatch under dev plugins.

Open the settings with `/overwatch` or the plugin's config button. The word list there is the one the parent edits.

## Run the home server

Nothing is published on the internet. The server listens on this machine's LAN address and on localhost, and it refuses a public address.

Install the .NET 10 runtime (the SDK is enough), then from this repository:

```
dotnet publish src/ChildSafety.Server/ChildSafety.Server.csproj -c Release -o publish
dotnet publish/ChildSafety.Server.dll --data C:\child-safety-data
```

On Linux or macOS, pass a data directory you control, such as `--data "$HOME/child-safety-data"`.

The first run writes a token to `server.json` in that folder and prints the addresses it is listening on, such as `http://192.168.1.20:8787/`. Open one of those addresses in a browser on the same home network and sign in with the token.

In the plugin settings, set the server address to that LAN address, a `.lan` name such as `https://arrakis.lan:8787`, or the server's hostname such as `https://arrakis:8787`, and paste the token. The plugin will not upload to a public domain.

Do not forward the port to the internet. Do not commit `server.json` or the records database.

To run from source without publishing:

```
dotnet run --project src/ChildSafety.Server -c Release -- --data C:\child-safety-data
```

`--port` changes the port (the default is 8787). `--bind 192.168.1.20` listens on that LAN address plus localhost. `--print-token` prints the token again.

On the Ubuntu machine at home, Docker can run this server. From this repository, the two commands are:

```
docker compose build
docker compose up -d
```

The compose file uses the host network and does not publish a port. The process binds this machine's LAN addresses and localhost, and it still refuses a public address. The token and `records.db` stay in the `child-safety-data` volume. `docker compose logs` shows the addresses and, on the first start, the token. `docker compose down` stops the server and keeps that volume.

## Build everything

```
dotnet test ChildSafety.slnx -c Release
```
