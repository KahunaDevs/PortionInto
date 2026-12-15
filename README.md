# PortionInto

A PlateUp! mod that lets you portion whatever you're holding straight onto a surface. Carry a
tray of cookies to a prep station, hold **Act**, and fill it without putting the tray down.

## How to use it

Hold a portionable item, face a surface and hold **Act**. A progress bar appears over the
surface. When it fills, one portion moves from your hands to the surface. Keep holding for the
next one.

## What to expect

- Each portion takes as long as it normally would, and the same speed bonuses and instant
  portioning tool apply.
- The last portion of something like a pizza stays in your hands. Let go of **Act** and put it down if needed.
- Letting go or turning away starts the portion again, as it does on a counter.
- The bar only appears if the portion can go there:
  - an empty counter or other surface that would accept it,
  - a plate or other item on a surface that it can be added to,
  - a prep station or other store that is empty or holds the same thing, and has room.
- A surface holds one portion, so to take several from a tray use a prep station.
- Items that are served by pressing a button, without a progress bar, work as they did before.

**Playing online:** only the host needs the mod.

## Installing

### Steam Workshop

Subscribe to the mod on the Steam Workshop https://steamcommunity.com/sharedfiles/filedetails/?id=3856432809

### Manual Installation

1. In Steam, right-click **PlateUp!**, then choose **Manage > Browse local files**.
2. Open the folder that contains `PlateUp.exe`.
3. Open the `Mods` folder, creating it if it isn't there.
4. Inside it, make a folder called `PortionInto`.
5. Copy `PortionInto-<version>.dll` into that folder.
6. Restart the game.

Keep only one version of the `.dll` in the folder. To remove the mod, delete the folder.

## Something not working?

Press `Windows + R`, paste `%USERPROFILE%\AppData\LocalLow\It's Happening\PlateUp` and press
Enter. Open `Player.log` and search for `PortionInto`. There is a line when the mod loads. If
there isn't one, check the install steps.

## Building it yourself

You need the .NET SDK (8 or newer) and PlateUp! installed. Harmony and KitchenLib aren't
required.

```
dotnet build -c Release
```

This also installs the mod into your game. If the game is not in the default Steam folder:

```
dotnet build -c Release -p:PlateUpGameDir="D:\SteamLibrary\steamapps\common\PlateUp\PlateUp"
```

To build against a folder of the game's DLLs instead:

```
dotnet build -c Release -p:ManagedDir=/path/to/dlls
```

## AI disclosure

This mod was made with the help of AI. The project was created using Claude Code, with the author directing the work. All code has been reviewed, approved and tested by the author. The thumbnail image was generated at the authors direction with GitHub Copilot using GPT Image 2.5 Flare.
