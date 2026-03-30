using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Haukcode.HighResolutionTimer
{
    /// <summary>
    /// High performance (precision) timer with async support.
    /// Uses TaskCompletionSource internally, which has slightly higher overhead
    /// than the synchronous HighResolutionTimer but supports multiple concurrent
    /// waiters and async/await patterns.
    /// </summary>
    public class AsyncHighResolutionTimer : IAsyncTimer, IDisposable
    {
        private readonly IAsyncTimer timer;

        public AsyncHighResolutionTimer()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                this.timer = new AsyncWindowsTimer();
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                this.timer = new AsyncMacOSTimer();
            }
            else
            {
                if (IntPtr.Size == 8)
                {
                    this.timer = new AsyncLinuxTimer64();
                }
                else
                {
                    this.timer = new AsyncLinuxTimer();
                }
            }
        }

        public void Dispose()
        {
            this.timer.Dispose();
        }

        /// <inheritdoc />
        public void SetPeriod(double periodMS)
        {
            if (periodMS < 1 || periodMS > TimeSpan.FromMinutes(15).TotalMilliseconds)
            {
                throw new ArgumentOutOfRangeException(nameof(periodMS), "Period cannot be greater than 15 minutes and has to be greater than 0 mS");
            }

            this.timer.SetPeriod(periodMS);
        }

        /// <inheritdoc />
        public void Start()
        {
            this.timer.Start();
        }

        /// <inheritdoc />
        public void Stop()
        {
            this.timer.Stop();
        }

        /// <inheritdoc />
        public void WaitForTrigger()
        {
            this.timer.WaitForTrigger();
        }

        /// <inheritdoc />
        public Task WaitForTriggerAsync()
        {
            return this.timer.WaitForTriggerAsync();
        }
    }
}
