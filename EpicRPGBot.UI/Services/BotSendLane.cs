using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace EpicRPGBot.UI.Services
{
    internal sealed class BotSendLane
    {
        private readonly object _sync = new object();
        private readonly Queue<TaskCompletionSource<bool>> _regularWaiters = new Queue<TaskCompletionSource<bool>>();
        private readonly Queue<TaskCompletionSource<bool>> _priorityWaiters = new Queue<TaskCompletionSource<bool>>();
        private bool _occupied;

        public bool HasWaitingPriority
        {
            get
            {
                lock (_sync)
                {
                    while (_priorityWaiters.Count > 0 && _priorityWaiters.Peek().Task.IsCompleted)
                        _priorityWaiters.Dequeue();

                    return _priorityWaiters.Count > 0;
                }
            }
        }

        public async Task WaitAsync(CancellationToken cancellationToken = default, bool priority = false)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TaskCompletionSource<bool> waiter;
            lock (_sync)
            {
                if (!_occupied)
                {
                    _occupied = true;
                    return;
                }

                waiter = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                (priority ? _priorityWaiters : _regularWaiters).Enqueue(waiter);
            }

            using (cancellationToken.Register(() => waiter.TrySetCanceled()))
                await waiter.Task.ConfigureAwait(false);
        }

        public void Release()
        {
            lock (_sync)
            {
                if (!_occupied) throw new SemaphoreFullException();
                _occupied = GrantNext(_priorityWaiters) || GrantNext(_regularWaiters);
            }
        }

        private static bool GrantNext(Queue<TaskCompletionSource<bool>> waiters)
        {
            while (waiters.Count > 0)
            {
                if (waiters.Dequeue().TrySetResult(true)) return true;
            }

            return false;
        }
    }
}
