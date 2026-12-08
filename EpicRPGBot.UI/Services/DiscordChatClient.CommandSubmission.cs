using System;
using System.Threading;
using System.Threading.Tasks;

namespace EpicRPGBot.UI.Services
{
    public sealed partial class DiscordChatClient
    {
        private readonly SemaphoreSlim _composerGate = new SemaphoreSlim(1, 1);

        private bool IsCommandPaused => CommandPause.GetRemaining(DateTimeOffset.UtcNow) > TimeSpan.Zero;

        private async Task<bool?> SubmitCommandAsync(string text, bool useFallback, CancellationToken cancellationToken)
        {
            while (true)
            {
                // The composer stays available to puzzle answers while regular commands wait.
                await CommandPause.WaitAsync(cancellationToken);
                await _composerGate.WaitAsync(cancellationToken);
                try
                {
                    if (IsCommandPaused) continue;
                    if (useFallback) await ClearComposerAsync();
                    if (!await FocusComposerAsync(cancellationToken)) return null;
                    if (IsCommandPaused) continue;

                    if (useFallback) return await SendWithExecCommandFallbackAsync(text);
                    if (await SendWithDevToolsAsync(text, cancellationToken)) return true;
                    await ClearComposerAsync();
                    if (!IsCommandPaused) return false;
                }
                finally
                {
                    _composerGate.Release();
                }
            }
        }

        private async Task ClearComposerAfterUnregisteredSendAsync(CancellationToken cancellationToken)
        {
            await _composerGate.WaitAsync(cancellationToken);
            try { await ClearComposerAsync(); }
            finally { _composerGate.Release(); }
        }

        internal async Task WaitForComposerIdleAsync()
        {
            await _composerGate.WaitAsync();
            _composerGate.Release();
        }
    }
}
