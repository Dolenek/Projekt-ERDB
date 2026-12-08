using System;
using System.Threading;
using System.Threading.Tasks;

namespace EpicRPGBot.UI.Services
{
    public sealed partial class DiscordChatClient
    {
        private readonly BotSendLane _composerGate = new BotSendLane();

        private bool ShouldYieldComposer => _composerGate.HasWaitingPriority ||
            CommandPause.GetRemaining(DateTimeOffset.UtcNow) > TimeSpan.Zero;

        private async Task<bool?> SubmitCommandAsync(string text, bool useFallback, CancellationToken cancellationToken)
        {
            while (true)
            {
                // The composer stays available to puzzle answers while regular commands wait.
                await CommandPause.WaitAsync(cancellationToken);
                await _composerGate.WaitAsync(cancellationToken);
                try
                {
                    if (ShouldYieldComposer) continue;
                    if (useFallback) await ClearComposerAsync();
                    if (!await FocusComposerAsync(cancellationToken)) return null;
                    if (ShouldYieldComposer) continue;

                    if (useFallback) return await SendWithExecCommandFallbackAsync(text);
                    if (await SendWithDevToolsAsync(text, cancellationToken)) return true;
                    await ClearComposerAsync();
                    if (!ShouldYieldComposer) return false;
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
