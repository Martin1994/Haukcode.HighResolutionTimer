using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Haukcode.HighResolutionTimer
{
    internal abstract class LinuxTimerBase<TTrigger> : IDisposable where TTrigger : struct, ITriggerPrimitive
    {
        private readonly int fileDescriptor;
        private readonly CancellationTokenSource cts = new CancellationTokenSource();
        protected TTrigger trigger;
        private bool isRunning;

        protected LinuxTimerBase(TTrigger trigger)
        {
            this.trigger = trigger;
            this.fileDescriptor = Interop.timerfd_create(Interop.ClockIds.CLOCK_MONOTONIC, 0);

            if (this.fileDescriptor == -1)
            {
                throw new Exception($"Unable to create timer, errno = {Marshal.GetLastWin32Error()}");
            }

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

            Interop.close(this.fileDescriptor);
        }

        private void SetFrequency(uint period)
        {
            uint sec = period / 1000000;
            uint ns = (period - (sec * 1000000)) * 1000;
            var itval = new Interop.itimerspec
            {
                it_interval = new Interop.timespec
                {
                    tv_sec = sec,
                    tv_nsec = ns
                },
                it_value = new Interop.timespec
                {

                    tv_sec = sec,
                    tv_nsec = ns
                }
            };

            int ret = Interop.timerfd_settime(this.fileDescriptor, 0, itval, null);
            if (ret != 0)
                throw new Exception($"Error from timerfd_settime = {Marshal.GetLastWin32Error()}");
        }

        private long Wait()
        {
            // Wait for the next timer event. If we have missed any the number is written to "missed"
            byte[] buf = new byte[16];
            var handle = GCHandle.Alloc(buf, GCHandleType.Pinned);
            IntPtr pointer = handle.AddrOfPinnedObject();
            int ret = Interop.read(this.fileDescriptor, pointer, buf.Length);
            // ret = bytes read
            long missed = Marshal.ReadInt64(pointer);
            handle.Free();

            if (ret < 0)
                throw new Exception($"Error in read = {Marshal.GetLastWin32Error()}");

            return missed;
        }
    }

    internal sealed class LinuxTimer : LinuxTimerBase<ManualResetEventTrigger>, ITimer
    {
        public LinuxTimer()
            : base(ManualResetEventTrigger.Create())
        {
        }
    }

    internal sealed class AsyncLinuxTimer : LinuxTimerBase<TaskCompletionSourceTrigger>, IAsyncTimer
    {
        public AsyncLinuxTimer()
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
