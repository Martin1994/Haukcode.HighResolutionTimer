using System;
using System.Threading;
using System.Threading.Tasks;

namespace Haukcode.HighResolutionTimer
{
    internal struct TaskCompletionSourceTrigger : IAsyncTriggerPrimitive
    {
        private TaskCompletionSource<bool> tcs;

        private TaskCompletionSourceTrigger(TaskCompletionSource<bool> tcs)
        {
            this.tcs = tcs;
        }

        public static TaskCompletionSourceTrigger Create()
        {
            return new TaskCompletionSourceTrigger(new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously));
        }

        public void Signal()
        {
            var old = Interlocked.Exchange(ref this.tcs, new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously));
            old.TrySetResult(true);
        }

        public void Wait()
        {
            Volatile.Read(ref this.tcs).Task.Wait();
        }

        public Task WaitAsync()
        {
            return Volatile.Read(ref this.tcs).Task;
        }

        public void Dispose()
        {
            Volatile.Read(ref this.tcs).TrySetCanceled();
        }
    }
}
