using System;
using System.Threading;
using System.Threading.Tasks;

namespace EpicRPGBot.UI.Services
{
    internal sealed class CommandSendPause
    {
        private readonly object _deadlineLock = new object();
        private DateTimeOffset _untilUtc;

        public void ExtendUntil(DateTimeOffset untilUtc)
        {
            lock (_deadlineLock)
            {
                if (untilUtc > _untilUtc) _untilUtc = untilUtc;
            }
        }

        public TimeSpan GetRemaining(DateTimeOffset nowUtc)
        {
            lock (_deadlineLock)
            {
                return _untilUtc > nowUtc ? _untilUtc - nowUtc : TimeSpan.Zero;
            }
        }

        public async Task WaitAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var remaining = GetRemaining(DateTimeOffset.UtcNow);
                if (remaining == TimeSpan.Zero) return;
                await Task.Delay((int)Math.Ceiling(remaining.TotalMilliseconds), cancellationToken);
            }
        }
    }
}
