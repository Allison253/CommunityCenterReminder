# Community Center Reminder

A SMAPI mod starter project for Stardew Valley 1.6. It shows a HUD banner when the player acquires an item that can fill an unsubmitted Community Center bundle slot.

## Open and run

1. Install the latest [SMAPI](https://smapi.io/) for Stardew Valley.
2. Open `CommunityCenterReminder.csproj` in Visual Studio 2022.
3. Restore NuGet packages if Visual Studio asks.
4. Choose **Build > Rebuild Solution**. The SMAPI build package should automatically copy the mod to Stardew Valley's `Mods` folder.
5. Choose **Debug > Start Debugging** to launch Stardew Valley with a debugger attached.

If the build package cannot find your game installation, create `%USERPROFILE%\\stardewvalley.targets` with:

```xml
<Project>
  <PropertyGroup>
    <GamePath>C:\\Path\\To\\Stardew Valley</GamePath>
  </PropertyGroup>
</Project>
```

## Current behavior

* Checks the save's active bundle data, rather than a fixed item list; this supports remixed bundles.
* Does not alert for already-submitted slots.
* Alerts once per distinct item each in-game day, so harvesting a large crop stack won't spam the HUD.
* Announces one matching bundle when an item can fit more than one incomplete bundle.

## Good next improvements

* Add `config.json` options for sound, screen position, and repeat behavior.
* Prefer the bundle closest to completion if an item fits several bundles.
* Add translations using SMAPI's i18n support.
