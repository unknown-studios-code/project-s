using System;
using Unity.Profiling;

namespace ProjectS.Tests.EditMode.Core
{
    /// <summary>Counts the garbage an action leaves, for the tests of code that must leave none.</summary>
    internal static class AllocationCounter
    {
        private const string AllocationMarker = "GC.Alloc";

        // One sample for each allocation. A failing test does not need to know how far past this it went.
        private const int Capacity = 1024;

        /// <summary>Runs an action once and counts what it allocated on this thread.</summary>
        /// <remarks>
        /// The Test Framework's AllocatingGCMemory constraint goes back to counting every thread before it reads the
        /// result, so an allocation of another thread fails a test that made none, about 3 times in 100 on a busy machine.
        /// </remarks>
        public static int Count(Action action)
        {
            const ProfilerRecorderOptions options =
                ProfilerRecorderOptions.CollectOnlyOnCurrentThread
                | ProfilerRecorderOptions.WrapAroundWhenCapacityReached
                | ProfilerRecorderOptions.KeepAliveDuringDomainReload;
            using var recorder = new ProfilerRecorder(ProfilerCategory.Memory, AllocationMarker, Capacity, options);
            recorder.Start();
            action();
            recorder.Stop();
            return recorder.Count;
        }
    }
}
