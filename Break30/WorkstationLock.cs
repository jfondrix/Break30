using System.Runtime.InteropServices;
using Microsoft.Win32;

// Locks Windows and knows whether it is locked, so breaks don't run while nobody is signed in.
static class WorkstationLock
{
    private static volatile bool locked;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool LockWorkStation();

    public static bool IsLocked => locked;

    // Call this on the main thread: the events arrive through its message loop.
    public static void Watch()
    {
        SystemEvents.SessionSwitch += (sender, e) =>
        {
            if (e.Reason == SessionSwitchReason.SessionLock)
                locked = true;
            else if (e.Reason == SessionSwitchReason.SessionUnlock)
                locked = false;
        };
    }

    public static bool Lock() => LockWorkStation();
}
