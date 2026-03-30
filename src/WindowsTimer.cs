using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Haukcode.HighResolutionTimer
{
    /// <summary>
    /// A timer based on the Windows Waitable Timer API with sub-millisecond precision.
    /// Uses SetWaitableTimer with a 100ns-resolution due time and manual re-arm in a
    /// scheduler thread, matching the timerfd approach used on Linux.
    /// </summary>
    internal abstract class WindowsTimerBase<TTrigger> : IDisposable where TTrigger : struct, ITriggerPrimitive
    {
        private bool disposed = false;
        private volatile bool schedulerHandleClosed = false;
        private double periodMs;
        private bool isRunning;
        private readonly IntPtr timerHandle;
        private readonly CancellationTokenSource cts = new CancellationTokenSource();
        protected TTrigger trigger;

        protected WindowsTimerBase(TTrigger trigger)
        {
            this.trigger = trigger;

            this.timerHandle = WindowsNativeMethods.CreateWaitableTimer(
                IntPtr.Zero, false, IntPtr.Zero);

            if (this.timerHandle == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                throw new Win32Exception(error);
            }

            ThreadPool.QueueUserWorkItem(Scheduler);
        }

        ~WindowsTimerBase()
        {
            Dispose(false);
        }

        /// <inheritdoc />
        public void SetPeriod(double periodMS)
        {
            this.periodMs = periodMS;
        }

        /// <inheritdoc />
        public void Start()
        {
            CheckDisposed();
            this.isRunning = true;
        }

        /// <inheritdoc />
        public void Stop()
        {
            CheckDisposed();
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
            Dispose(true);
        }

        private void Scheduler(object state)
        {
            while (!this.cts.IsCancellationRequested)
            {
                double period = this.periodMs;
                if (period <= 0)
                {
                    Thread.Sleep(1);
                    continue;
                }

                // Convert ms to 100ns intervals; negative value = relative time from now.
                // This gives sub-millisecond precision (e.g. 16.67ms = -166700 units).
                long dueTime = -(long)(period * 10_000);

                if (!WindowsNativeMethods.SetWaitableTimer(
                    this.timerHandle, ref dueTime, 0,
                    IntPtr.Zero, IntPtr.Zero, false))
                {
                    break;
                }

                uint result = WindowsNativeMethods.WaitForSingleObject(
                    this.timerHandle, WindowsNativeMethods.INFINITE);

                if (result != 0)
                    break;

                if (this.isRunning && !this.cts.IsCancellationRequested)
                    this.trigger.Signal();
            }

            this.schedulerHandleClosed = true;
            WindowsNativeMethods.CloseHandle(this.timerHandle);
            this.cts.Dispose();
            this.trigger.Dispose();
        }

        private void CheckDisposed()
        {
            if (this.disposed)
                throw new ObjectDisposedException(GetType().Name);
        }

        private void Dispose(bool disposing)
        {
            if (this.disposed)
                return;

            this.disposed = true;
            this.isRunning = false;
            this.cts.Cancel();

            // Signal the timer immediately to unblock WaitForSingleObject in the scheduler thread.
            // Guard against the handle already being closed by the scheduler thread.
            if (!this.schedulerHandleClosed)
            {
                long dueTime = -1; // 100ns = fires almost immediately
                WindowsNativeMethods.SetWaitableTimer(
                    this.timerHandle, ref dueTime, 0,
                    IntPtr.Zero, IntPtr.Zero, false);
            }

            if (disposing)
            {
                GC.SuppressFinalize(this);
            }
        }
    }

    /// <inheritdoc />
    internal sealed class WindowsTimer : WindowsTimerBase<ManualResetEventTrigger>, ITimer
    {
        public WindowsTimer()
            : base(ManualResetEventTrigger.Create())
        {
        }
    }

    /// <inheritdoc />
    internal sealed class AsyncWindowsTimer : WindowsTimerBase<TaskCompletionSourceTrigger>, IAsyncTimer
    {
        public AsyncWindowsTimer()
            : base(TaskCompletionSourceTrigger.Create())
        {
        }

        /// <inheritdoc />
        public Task WaitForTriggerAsync()
        {
            return this.trigger.WaitAsync();
        }
    }

    internal static class WindowsNativeMethods
    {
        internal const uint INFINITE = 0xFFFFFFFF;

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern IntPtr CreateWaitableTimer(
            IntPtr lpTimerAttributes,
            bool bManualReset,
            IntPtr lpTimerName);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern bool SetWaitableTimer(
            IntPtr hTimer,
            ref long lpDueTime,
            int lPeriod,
            IntPtr pfnCompletionRoutine,
            IntPtr lpArgToCompletionRoutine,
            bool fResume);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern bool CloseHandle(IntPtr hObject);
    }
}
