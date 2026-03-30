using System;
using System.Threading.Tasks;

namespace Haukcode.HighResolutionTimer
{
    public interface ITimer : IDisposable
    {
        /// <summary>
        /// Set the frequency of the timer in milliseconds. For example 25 ms would generate a 40 Hz timer (1000/25=40)
        /// </summary>
        /// <param name="periodMS">Period in MS</param>
        void SetPeriod(double periodMS);

        /// <summary>
        /// Wait for the next trigger (blocking)
        /// </summary>
        void WaitForTrigger();

        /// <summary>
        /// Start the timer
        /// </summary>
        void Start();

        /// <summary>
        /// Stop the timer
        /// </summary>
        void Stop();
    }

    public interface IAsyncTimer : ITimer
    {
        /// <summary>
        /// Wait for the next trigger (async)
        /// </summary>
        Task WaitForTriggerAsync();
    }
}
