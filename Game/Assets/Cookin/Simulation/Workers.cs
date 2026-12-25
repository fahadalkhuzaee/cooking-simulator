using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Cookin.Simulation
{
    /// <summary>
    /// Spreads work over the processor. A browser gives C# only one thread, so there everything runs in turn, with the same results.
    /// </summary>
    public static class Workers
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        public static bool Alone => true;
#else
        /// <summary>Set to work as a browser would, to test that.</summary>
        public static bool Alone { get; set; }
#endif

        /// <summary>In the background, or at once when there is only one thread.</summary>
        public static Task Run(Action work)
        {
            if (!Alone) return Task.Run(work);
            try
            {
                work();
                return Task.CompletedTask;
            }
            catch (Exception problem)
            {
                return Task.FromException(problem);
            }
        }

        public static void For(int from, int to, Action<int> work)
        {
            if (!Alone) Parallel.For(from, to, work);
            else
                for (int i = from; i < to; i++) work(i);
        }

        public static void ForEach<T>(IEnumerable<T> items, Action<T> work)
        {
            if (!Alone) Parallel.ForEach(items, work);
            else
                foreach (T item in items) work(item);
        }

        public static void Both(Action first, Action second)
        {
            if (!Alone) Parallel.Invoke(first, second);
            else
            {
                first();
                second();
            }
        }
    }
}
