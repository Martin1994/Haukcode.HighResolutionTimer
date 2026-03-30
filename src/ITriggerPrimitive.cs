using System;
using System.Threading.Tasks;

namespace Haukcode.HighResolutionTimer
{
    internal interface ITriggerPrimitive : IDisposable
    {
        void Signal();

        void Wait();
    }

    internal interface IAsyncTriggerPrimitive : ITriggerPrimitive
    {
        Task WaitAsync();
    }
}
