using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace NetworkProfileManager.Helpers
{
    /// <summary>
    /// One ordinary application instance per user and Windows session (AUD-01). A second
    /// copy shared the same data root and its project-session save deleted the first
    /// copy's unsaved drafts; it also added a second tray icon, monitor and elevated worker.
    /// A second launch asks the running copy to show its window and exits. The signal is a
    /// named event that carries no data. Worker modes (elevated apply, update handoff,
    /// package self-test) are dispatched before this guard and are never affected.
    /// </summary>
    internal sealed class SingleInstance : IDisposable
    {
        private readonly Mutex _mutex;
        private readonly EventWaitHandle _show;
        private RegisteredWaitHandle? _wait;

        private SingleInstance(Mutex mutex, EventWaitHandle show)
        {
            _mutex = mutex;
            _show = show;
        }

        /// <summary>Per-user base name; demo runs use their own so screenshots never meet the real app.</summary>
        internal static string NameFor(string? userSid, bool demo)
        {
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userSid ?? "unknown")))[..16];
            return @"Local\AVNetworkToolkit_Instance_" + hash + (demo ? "_Demo" : "");
        }

        internal static string CurrentUserName(bool demo)
        {
            using var identity = WindowsIdentity.GetCurrent();
            return NameFor(identity.User?.Value, demo);
        }

        /// <summary>
        /// Returns the guard for the first instance, or null when another instance owns the
        /// name. In that case the running copy was asked to show its window unless
        /// <paramref name="showExisting"/> is false (autostart with --minimized).
        /// </summary>
        internal static SingleInstance? TryAcquire(string name, bool showExisting)
        {
            // The event exists before the mutex, so a second launch that sees the mutex can
            // always open the event.
            var show = new EventWaitHandle(false, EventResetMode.AutoReset, name + "_Show");
            Mutex? mutex = null;
            try
            {
                mutex = new Mutex(false, name, out bool createdNew);
                if (createdNew) return new SingleInstance(mutex, show);
            }
            catch
            {
                mutex?.Dispose();
                show.Dispose();
                throw;
            }
            mutex.Dispose();
            show.Dispose();
            if (showExisting) SignalExisting(name);
            return null;
        }

        /// <summary>Calls <paramref name="onShowRequested"/> on a pool thread for every later launch.</summary>
        internal void Listen(Action onShowRequested)
        {
            _wait?.Unregister(null);
            _wait = ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => onShowRequested(), null,
                Timeout.Infinite, executeOnlyOnce: false);
        }

        private static void SignalExisting(string name)
        {
            try
            {
                // The new launch holds the foreground right; let the running copy take it.
                AllowSetForegroundWindow(AsfwAny);
                using var show = EventWaitHandle.OpenExisting(name + "_Show");
                show.Set();
            }
            catch (WaitHandleCannotBeOpenedException) { }
            catch (UnauthorizedAccessException) { }
        }

        public void Dispose()
        {
            _wait?.Unregister(null);
            _wait = null;
            _show.Dispose();
            _mutex.Dispose();
        }

        private const int AsfwAny = -1;
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AllowSetForegroundWindow(int processId);
    }
}
