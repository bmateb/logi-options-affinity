namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;

    /// <summary>
    /// Merges fast dial movement. While a change is being applied, further ticks of the same dial add up and
    /// are then applied in one go, so Affinity never falls behind the hand and history stays short.
    /// </summary>
    public sealed class TickAccumulator
    {
        private readonly Func<String, Int32, Task> _apply;
        private readonly Dictionary<String, Int32> _waiting = [];

        public TickAccumulator(Func<String, Int32, Task> apply) => this._apply = apply;

        /// <summary>Adds ticks. The returned task completes when the dial has caught up.</summary>
        public Task Add(String dial, Int32 ticks)
        {
            lock (this._waiting)
            {
                if (this._waiting.TryGetValue(dial, out var sum))
                {
                    this._waiting[dial] = sum + ticks;
                    return Task.CompletedTask;
                }

                this._waiting[dial] = ticks;
            }

            return Task.Run(() => this.DrainAsync(dial));
        }

        private async Task DrainAsync(String dial)
        {
            while (true)
            {
                Int32 ticks;
                lock (this._waiting)
                {
                    ticks = this._waiting[dial];
                    if (ticks == 0)
                    {
                        this._waiting.Remove(dial);
                        return;
                    }

                    this._waiting[dial] = 0;
                }

                try
                {
                    await this._apply(dial, ticks).ConfigureAwait(false);
                }
                catch
                {
                    lock (this._waiting)
                    {
                        this._waiting.Remove(dial);
                    }

                    throw;
                }
            }
        }
    }
}
