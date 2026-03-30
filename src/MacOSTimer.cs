using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Haukcode.HighResolutionTimer
{
    internal abstract class MacOSTimerBase<TTrigger> : IDisposable where TTrigger : struct, ITriggerPrimitive
    {
        private readonly int kqueueFd;
        private readonly CancellationTokenSource cts = new CancellationTokenSource();
        protected TTrigger trigger;
        private bool isRunning;

        protected MacOSTimerBase(TTrigger trigger)
        {
            this.trigger = trigger;
            this.kqueueFd = MacOSNativeMethods.kqueue();

            if (this.kqueueFd == -1)
            {
                throw new Exception($"Unable to create kqueue, errno = {Marshal.GetLastWin32Error()}");
            }

            ThreadPool.QueueUserWorkItem(Scheduler);
        }

        /// <inheritdoc />
        public void SetPeriod(double periodMS)
        {
            var kev = new MacOSNativeMethods.KEvent
            {
                ident = 1,
                filter = MacOSNativeMethods.EVFILT_TIMER,
                flags = MacOSNativeMethods.EV_ADD | MacOSNativeMethods.EV_ENABLE,
                fflags = MacOSNativeMethods.NOTE_USECONDS,
                data = (long)(periodMS * 1000),
                udata = IntPtr.Zero
            };

            int ret = MacOSNativeMethods.kevent(this.kqueueFd, ref kev, 1, IntPtr.Zero, 0, IntPtr.Zero);
            if (ret == -1)
            {
                throw new Exception($"Error from kevent = {Marshal.GetLastWin32Error()}");
            }
        }

        /// <inheritdoc />
        public void Start()
        {
            this.isRunning = true;
        }

        /// <inheritdoc />
        public void Stop()
        {
            this.isRunning = false;
        }

        /// <inheritdoc />
        public void WaitForTrigger()
        {
            this.trigger.Wait();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            this.cts.Cancel();
            this.trigger.Signal();
        }

        private void Scheduler(object state)
        {
            while (!this.cts.IsCancellationRequested)
            {
                var result = new MacOSNativeMethods.KEvent();
                int ret = MacOSNativeMethods.kevent_wait(this.kqueueFd, IntPtr.Zero, 0, ref result, 1, IntPtr.Zero);

                if (ret > 0 && this.isRunning)
                {
                    this.trigger.Signal();
                }
            }

            MacOSNativeMethods.close(this.kqueueFd);
            this.cts.Dispose();
            this.trigger.Dispose();
        }
    }

    internal sealed class MacOSTimer : MacOSTimerBase<ManualResetEventTrigger>, ITimer
    {
        public MacOSTimer()
            : base(ManualResetEventTrigger.Create())
        {
        }
    }

    internal sealed class AsyncMacOSTimer : MacOSTimerBase<TaskCompletionSourceTrigger>, IAsyncTimer
    {
        public AsyncMacOSTimer()
            : base(TaskCompletionSourceTrigger.Create())
        {
        }

        /// <inheritdoc />
        public Task WaitForTriggerAsync()
        {
            return this.trigger.WaitAsync();
        }
    }

    internal static class MacOSNativeMethods
    {
        internal const short EVFILT_TIMER = -7;
        internal const ushort EV_ADD = 0x0001;
        internal const ushort EV_ENABLE = 0x0004;
        internal const uint NOTE_USECONDS = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        internal struct KEvent
        {
            public ulong ident;
            public short filter;
            public ushort flags;
            public uint fflags;
            public long data;
            public IntPtr udata;
        }

        [DllImport("libc", SetLastError = true)]
        internal static extern int kqueue();

        [DllImport("libc", SetLastError = true)]
        internal static extern int kevent(int kq, ref KEvent changelist, int nchanges, IntPtr eventlist, int nevents, IntPtr timeout);

        [DllImport("libc", SetLastError = true, EntryPoint = "kevent")]
        internal static extern int kevent_wait(int kq, IntPtr changelist, int nchanges, ref KEvent eventlist, int nevents, IntPtr timeout);

        [DllImport("libc")]
        internal static extern int close(int fd);
    }
}
