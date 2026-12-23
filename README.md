Break reminder for windows.
Reminds to take a break for 3 minutes every 30 minutes.

Comes as tray icon, you can right click to exit.

Each break opens a full-screen card with a sound and one small movement. Leave the computer and
the break starts by itself after 10 seconds without mouse or keyboard. A plant then grows while
you're away and flowers at the end. Moving the mouse or pressing Esc during the break ends it and
loses the plant. A **Skip** button appears on the card after 2 seconds.

After 3 minutes the finished plant shows for 5 seconds and the window closes. Turn on
**Lock PC After Break** in the tray menu to have Windows lock at that point as well. It doesn't lock
if you skip, come back early or move the mouse while the plant is showing. No breaks start while the
PC is locked.

Finished plants are kept in `%LOCALAPPDATA%\Break30\garden.json`, so updates don't remove them.
Turn sounds on or off with **Break Sounds** in the tray menu, and edit `movements` in
`settings.json` to change the suggestions.


Reminders only run during working hours: from 06:00 to 18:30 local time by default.
To change either time, right-click the tray icon and pick **Start Reminders At** or
**Stop Reminders At** (a preset time, **Custom...**, or turn the limit off). The choice is
saved to `startRemindersAt` / `stopRemindersAt` in `settings.json` next to `Break30.exe`,
which you can also edit by hand (restart Break30 afterwards).
"Start Break Now" from the tray menu still works outside those hours.
