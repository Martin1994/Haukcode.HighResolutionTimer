using System;
using System.Threading;

namespace Haukcode.HighResolutionTimer
{
    internal struct ManualResetEventTrigger : ITriggerPrimitive
    {
        private readonly ManualResetEvent mre;

        private ManualResetEventTrigger(ManualResetEvent mre)
        {
            this.mre = mre;
        }

        public static ManualResetEventTrigger Create()
        {
            return new ManualResetEventTrigger(new ManualResetEvent(false));
        }

        public void Signal()
        {
            this.mre.Set();
        }

        public void Wait()
        {
            this.mre.WaitOne();
            this.mre.Reset();
        }

        public void Dispose()
        {
            this.mre.Dispose();
        }
    }
}
