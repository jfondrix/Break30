# Break30

A break reminder for Windows that gets you away from the computer for 3 minutes every 30 minutes.
Each break suggests a short exercise, or a light break if you prefer, and finishing one grows a plant
for your garden.

![A break card that suggests 2 rounds of 10 squats, with the buttons Light break and Skip](docs/card.png)

| While you're away | When you finish |
| --- | --- |
| ![A plant halfway through growing](docs/growing.png) | ![A finished golden sunflower](docs/finished.png) |

## Install

1. Download `Break30Setup` from the [latest release](https://github.com/jfondrix/Break30/releases/latest).
2. Run it. The setup isn't signed, so Windows may warn you first: choose **More info**, then **Run anyway**.
3. Look for the Break30 icon in the tray, next to the clock.

It needs 64-bit Windows 10 or 11 and nothing else. Installing a newer version keeps your settings and garden.

## How a break works

1. On the hour and half hour, a full-screen card opens with a sound and a short exercise. Breaks
   take turns between legs, upper back, heart and lungs, chest and arms, hips, core, and calves and
   balance. None of them needs equipment.
   Not in the mood? **Light break** swaps it for something like looking out of the window. It grows a
   plant just the same. That button and **Skip** appear after 2 seconds.
2. Leave the computer. The break starts by itself after 10 seconds without mouse or keyboard, and a
   plant grows while you're away. The exercise stays on the screen.
   Moving the mouse during the break ends it, and that plant is lost.
3. After 3 minutes a chime plays, the finished plant shows for 5 seconds and the window closes.
   The plant joins the garden along the bottom of the screen.

A break also starts if you're only watching a video or listening in a call, so skip it if you need the screen.

## Settings

Right-click the tray icon:

- **Start Break Now**, **Pause 1 Hour** and **Pause 2 Hours**.
- **Start Reminders At** and **Stop Reminders At**: 06:00 to 18:30 unless you change it.
  "Start Break Now" also works outside those hours.
- **Break Sounds**: turns the sounds on or off.
- **Lock PC After Break**: locks Windows when a break is finished, so coming back means signing in.
  Off by default. It doesn't lock if you skip, come back early or move the mouse while the plant is
  showing. No breaks start while the PC is locked.

For the rest, edit `settings.json` next to `Break30.exe` and restart Break30. For example,
`exercises` and `lightBreaks` hold the suggestions and `breakLengthMinutes` the length of a break.
Settings from before this version don't have those two lists and use the built-in ones, which you can copy from
[settings.json](Break30/settings.json). The old `movements` list is no longer used.

Your garden is stored in `%LOCALAPPDATA%\Break30\garden.json`.

## Build the installer

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Inno Setup 6](https://jrsoftware.org/isinfo.php).
From the repository folder, empty `publish` if it exists, then run:

```
dotnet publish Break30\Break30.csproj -c Release -r win-x64 --self-contained true -o publish
iscc break_setup.iss
```

The setup file ends up in `installer`. For a new version, change `Version` in `Break30/Break30.csproj`
and `MyAppVersion` in `break_setup.iss`, and add its notes as `docs/release-notes/v<version>.md`. Pushing the
tag `v<version>` then builds, tests and publishes the release on GitHub.

## License

[MIT](LICENSE)
