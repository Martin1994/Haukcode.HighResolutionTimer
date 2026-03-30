using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Haukcode.HighResolutionTimer
{
    /// <summary>
    /// High performance (precision) timer
    /// </summary>
    public class HighResolutionTimer : ITimer, IDisposable
    {
        private readonly ITimer timer;

        public HighResolutionTimer()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                this.timer = new WindowsTimer();
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                this.timer = new MacOSTimer();
            else
            {
                if (IntPtr.Size == 8)
                    this.timer = new LinuxTimer64();
                else
                    this.timer = new LinuxTimer();
            }
        }

        /// <summary>
        /// Dispose all resources
        /// </summary>
        public void Dispose()
        {
            this.timer.Dispose();
        }

        /// <inheritdoc />
        public void SetPeriod(double periodMS)
        {
            if (periodMS < 1 || periodMS > TimeSpan.FromMinutes(15).TotalMilliseconds)
                throw new ArgumentOutOfRangeException(nameof(periodMS), "Period cannot be greater than 15 minutes and has to be greater than 0 mS");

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
    }
}
