using System;
using System.Threading;
using System.Threading.Tasks;
using EpicRPGBot.UI.Models;
using EpicRPGBot.UI.Services;

namespace EpicRPGBot.UI
{
    public sealed partial class BotEngine
    {
        private const int InteractivePromptPendingPollDelayMs = 100;

        public async Task<bool> SendImmediateAsync(string text)
        {
            var ok = await SendAndEmitAsync(text, null, false);
            return ok;
        }

        internal async Task<ConfirmedCommandSendResult> SendConfirmedCommandAsync(
            string text,
            Action<DiscordMessageSnapshot> onOutgoingSnapshotRegistered = null)
        {
            return await SendConfirmedCommandWithGuardRecoveryAsync(
                text,
                snapshot => OnCommandSent?.Invoke(text, snapshot),
                onOutgoingSnapshotRegistered);
        }

        private async Task SendQueuedCooldownSnapshotAsync()
        {
            try
            {
                if (!_running || Interlocked.CompareExchange(ref _queuedCooldownSnapshot, 1, 1) != 1)
                {
                    return;
                }

                if (IsGuardIncidentActive)
                {
                    ReportSolverInfo("Skipped queued 'rpg cd' while EPIC GUARD incident is active.");
                    return;
                }

                await SendConfirmedCommandWithGlobalCooldownAsync(
                    "rpg cd",
                    snapshot => OnCommandSent?.Invoke("rpg cd", snapshot),
                    null,
                    false);
            }
            finally
            {
                Interlocked.Exchange(ref _queuedCooldownSnapshot, 0);
            }
        }

        private async Task RespectMinimumCommandGapAsync()
        {
            await WaitForMinimumCommandGapAsync(_stopCancellation.Token);
            await _commandPause.WaitAsync(_stopCancellation.Token);
        }

        private async Task WaitForMinimumCommandGapAsync(CancellationToken cancellationToken)
        {
            var elapsed = DateTime.UtcNow - _lastCommandSentUtc;
            if (elapsed < TimeSpan.FromMilliseconds(GlobalCommandGapMs))
            {
                await SafeDelay(
                    (int)Math.Ceiling((TimeSpan.FromMilliseconds(GlobalCommandGapMs) - elapsed).TotalMilliseconds),
                    cancellationToken);
            }
        }

        internal async Task<bool> SendImmediateAsync(string text, Action<Models.DiscordMessageSnapshot> onOutgoingRegistered)
        {
            var ok = await SendAndEmitAsync(text, onOutgoingRegistered, false);
            return ok;
        }

        private async Task<bool> SendAndEmitAsync(
            string text,
            Action<Models.DiscordMessageSnapshot> onOutgoingRegistered = null,
            bool allowDuringGuard = false)
        {
            if (ReportBlockedOutgoingForGuard(text, allowDuringGuard))
            {
                return false;
            }

            if (ConfirmedCommandSender.RequiresReplyConfirmation(text))
            {
                return await SendConfirmedCommandWithGlobalCooldownAsync(
                    text,
                    snapshot => OnCommandSent?.Invoke(text, snapshot),
                    onOutgoingRegistered,
                    allowDuringGuard);
            }

            return await SendRawWithGlobalCooldownAsync(
                text,
                allowDuringGuard,
                snapshot =>
                {
                    OnCommandSent?.Invoke(text, snapshot);
                    onOutgoingRegistered?.Invoke(snapshot);
                });
        }

        internal async Task WaitForSendLaneIdleAsync()
        {
            await _sendGate.WaitAsync();
            _sendGate.Release();
        }

        internal Task WaitForCommandPauseAsync(CancellationToken cancellationToken) =>
            _commandPause.WaitAsync(cancellationToken);

        private async Task<bool> SendConfirmedCommandWithGlobalCooldownAsync(
            string text,
            Action<DiscordMessageSnapshot> onOutgoingRegistered,
            Action<Models.DiscordMessageSnapshot> onOutgoingSnapshotRegistered = null,
            bool allowDuringGuard = false)
        {
            var result = await SendConfirmedCommandWithGuardRecoveryAsync(
                text,
                onOutgoingRegistered,
                onOutgoingSnapshotRegistered,
                allowDuringGuard);
            return result.IsConfirmed;
        }

        private async Task<ConfirmedCommandSendResult> SendConfirmedCommandWithGlobalCooldownCoreAsync(
            string text,
            Action<DiscordMessageSnapshot> onOutgoingRegistered,
            Action<DiscordMessageSnapshot> onOutgoingSnapshotRegistered = null,
            bool allowDuringGuard = false,
            bool allowDuringInteractivePrompt = false,
            Action<GuardedCommandRecoveryRegistration> onGuardDetected = null)
        {
            while (true)
            {
                if (ReportBlockedOutgoingForGuard(text, allowDuringGuard))
                {
                    return new ConfirmedCommandSendResult(null, null, 0);
                }

                if (!await WaitForInteractivePromptWindowAsync(allowDuringInteractivePrompt))
                {
                    return new ConfirmedCommandSendResult(null, null, 0);
                }

                try
                {
                    await _sendGate.WaitAsync(_stopCancellation.Token);
                }
                catch (OperationCanceledException)
                {
                    return new ConfirmedCommandSendResult(null, null, 0);
                }

                if (ShouldBlockOutgoingForGuard(allowDuringGuard))
                {
                    _sendGate.Release();
                    ReportSolverInfo($"Blocked '{text}' while EPIC GUARD incident is active.");
                    return new ConfirmedCommandSendResult(null, null, 0);
                }

                if (allowDuringInteractivePrompt || !IsInteractivePromptPending())
                {
                    break;
                }

                _sendGate.Release();
            }

            try
            {
                if (ReportBlockedOutgoingForGuard(text, allowDuringGuard))
                {
                    return new ConfirmedCommandSendResult(null, null, 0);
                }

                await RespectMinimumCommandGapAsync();

                if (ReportBlockedOutgoingForGuard(text, allowDuringGuard))
                {
                    return new ConfirmedCommandSendResult(null, null, 0);
                }

                var isChimneyCommand = string.Equals(text, ChristmasChimneyReplyParser.Command, StringComparison.OrdinalIgnoreCase);
                if (isChimneyCommand && _chimneySendPending && !CanSendScheduledChristmasChimney())
                    return new ConfirmedCommandSendResult(null, null, 0);

                ConfirmedCommandSendResult result;
                _activeConfirmedCommand = text;
                try
                {
                    result = await _confirmedCommandSender.SendAsync(
                        text,
                        snapshot =>
                        {
                            _lastCommandSentUtc = DateTime.UtcNow;
                            if (isChimneyCommand)
                                RegisterChristmasChimneyVisit(snapshot);
                            onOutgoingRegistered?.Invoke(snapshot);
                            onOutgoingSnapshotRegistered?.Invoke(snapshot);
                        },
                        _stopCancellation.Token);
                }
                finally
                {
                    _activeConfirmedCommand = string.Empty;
                }

                if (result.IsConfirmed)
                {
                    if (await TryHandleGuardedCommandResultAsync(
                        result,
                        text,
                        onGuardDetected))
                    {
                        return result;
                    }

                    ProcessObservedSnapshot(result.ReplyMessage, true);
                    await ProcessIncomingMessagesAsync();
                    return result;
                }

                return result;
            }
            catch (OperationCanceledException)
            {
                return new ConfirmedCommandSendResult(null, null, 0);
            }
            finally
            {
                _sendGate.Release();
            }
        }

        private async Task<bool> SendRawWithGlobalCooldownAsync(
            string text,
            bool allowDuringGuard = false,
            Action<DiscordMessageSnapshot> onOutgoingRegistered = null)
        {
            while (true)
            {
                if (ReportBlockedOutgoingForGuard(text, allowDuringGuard))
                {
                    return false;
                }

                if (!await WaitForInteractivePromptWindowAsync())
                {
                    return false;
                }

                try
                {
                    await _sendGate.WaitAsync(_stopCancellation.Token);
                }
                catch (OperationCanceledException)
                {
                    return false;
                }

                if (ShouldBlockOutgoingForGuard(allowDuringGuard))
                {
                    _sendGate.Release();
                    ReportSolverInfo($"Blocked '{text}' while EPIC GUARD incident is active.");
                    return false;
                }

                if (!IsInteractivePromptPending())
                {
                    break;
                }

                _sendGate.Release();
            }

            try
            {
                if (ReportBlockedOutgoingForGuard(text, allowDuringGuard))
                {
                    return false;
                }

                await RespectMinimumCommandGapAsync();

                if (ReportBlockedOutgoingForGuard(text, allowDuringGuard))
                {
                    return false;
                }

                var outgoing = await _chatClient.SendMessageAndWaitForOutgoingAsync(text, _stopCancellation.Token);
                if (outgoing != null)
                {
                    _lastCommandSentUtc = DateTime.UtcNow;
                    onOutgoingRegistered?.Invoke(outgoing);
                }

                return outgoing != null;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            finally
            {
                _sendGate.Release();
            }
        }

        private async Task<bool> WaitForInteractivePromptWindowAsync(bool allowDuringInteractivePrompt = false)
        {
            if (allowDuringInteractivePrompt)
            {
                return true;
            }

            while (IsInteractivePromptPending())
            {
                try
                {
                    await SafeDelay(InteractivePromptPendingPollDelayMs, _stopCancellation.Token);
                }
                catch (OperationCanceledException)
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsInteractivePromptPending()
        {
            return _interactivePromptGate.IsAnyPending;
        }
    }
}
