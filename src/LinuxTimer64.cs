using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Haukcode.HighResolutionTimer
{
    internal abstract class LinuxTimer64Base<TTrigger> : IDisposable where TTrigger : struct, ITriggerPrimitive
    {
        private readonly int fileDescriptor;
        private readonly CancellationTokenSource cts = new CancellationTokenSource();
        protected TTrigger trigger;
        private bool isRunning;

        protected LinuxTimer64Base(TTrigger trigger)
        {
            this.trigger = trigger;
            this.fileDescriptor = Interop64.timerfd_create(Interop64.ClockIds.CLOCK_MONOTONIC, 0);

            if (this.fileDescriptor == -1)
                throw new Exception($"Unable to create timer, errno = {Marshal.GetLastWin32Error()}");

            ThreadPool.QueueUserWorkItem(Scheduler);
        }

        /// <inheritdoc />
        public void SetPeriod(double periodMS)
        {
            SetFrequency((uint)(periodMS * 1_000));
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
                Wait();

                if (this.isRunning)
                    this.trigger.Signal();
            }

            Interop64.close(this.fileDescriptor);
        }

        private void SetFrequency(uint period)
        {
            uint sec = period / 1000000;
            uint ns = (period - (sec * 1000000)) * 1000;
            var itval = new Interop64.itimerspec64
            {
                it_interval = new Interop64.timespec64
                {
                    tv_sec = sec,
                    tv_nsec = ns
                },
                it_value = new Interop64.timespec64
                {
                    tv_sec = sec,
                    tv_nsec = ns
                }
            };

            int ret = Interop64.timerfd_settime(this.fileDescriptor, 0, itval, null);
            if (ret != 0)
                throw new Exception($"Error from timerfd_settime = {Marshal.GetLastWin32Error()}");
        }

        private long Wait()
        {
            // Wait for the next timer event. If we have missed any the number is written to "missed"
            byte[] buf = new byte[8];
            var handle = GCHandle.Alloc(buf, GCHandleType.Pinned);
            try
            {
                IntPtr pointer = handle.AddrOfPinnedObject();

                long ret = Interop64.read(this.fileDescriptor, pointer, 8);
                // ret = bytes read
                if (ret < 0)
                    throw new Exception($"Error in read = {Marshal.GetLastWin32Error()}");

                long missed = Marshal.ReadInt64(pointer);

                return missed;
            }
            finally
            {
                handle.Free();
            }
        }
    }

    internal sealed class LinuxTimer64 : LinuxTimer64Base<ManualResetEventTrigger>, ITimer
    {
        public LinuxTimer64()
            : base(ManualResetEventTrigger.Create())
        {
        }
    }

    internal sealed class AsyncLinuxTimer64 : LinuxTimer64Base<TaskCompletionSourceTrigger>, IAsyncTimer
    {
        public AsyncLinuxTimer64()
            : base(TaskCompletionSourceTrigger.Create())
        {
        }

        /// <inheritdoc />
        public Task WaitForTriggerAsync()
        {
            return this.trigger.WaitAsync();
        }
    }
}
