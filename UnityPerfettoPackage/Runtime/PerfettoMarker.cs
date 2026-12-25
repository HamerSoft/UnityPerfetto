using System;
using System.Threading;

namespace Hamersoft.UnityPerfetto
{
    /// <summary>
    /// Reusable, ProfilerMarker-style helper for tracing a named slice with a default category.
    /// Safe no-op off Android / in the Editor.
    /// </summary>
    public sealed class PerfettoMarker
    {
        public const string DefaultCategory = "unity";

        public string Name { get; }
        public string Category { get; }

        public PerfettoMarker(string name, string category = DefaultCategory)
        {
            Name = string.IsNullOrEmpty(name) ? "unnamed" : name;
            Category = string.IsNullOrEmpty(category) ? DefaultCategory : category;
        }

        /// <summary>
        /// Begins the slice and returns a scope that ends it on Dispose. Independent per call,
        /// so nested using statements balance correctly.
        /// </summary>
        public IDisposable Auto()
        {
            Begin();
            return new Scope(Category);
        }

        public void Begin()
        {
            Perfetto.BeginSlice(Category, Name);
        }

        public void End()
        {
            Perfetto.EndSlice(Category);
        }

        private sealed class Scope : IDisposable
        {
            private string _category;

            public Scope(string category)
            {
                _category = category;
            }

            public void Dispose()
            {
                var category = Interlocked.Exchange(ref _category, null);
                if (category == null) return;
                Perfetto.EndSlice(category);
            }
        }
    }
}
