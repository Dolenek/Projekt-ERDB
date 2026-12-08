using System;
using System.Threading.Tasks;
using EpicRPGBot.UI.Models;
using EpicRPGBot.UI.Services;

namespace EpicRPGBot.UI
{
    public sealed partial class BotEngine
    {
        private static readonly TimeSpan ChimneyReplyWindow = TimeSpan.FromMinutes(1);
        private bool _chimneyAvailable;
        private bool _chimneySendPending;
        private string _chimneyOutgoingId;
        private DateTimeOffset _chimneyReplyDeadlineUtc;
        private string _chimneyCooldownOwner;
        private string _lastChimneyCooldownSnapshotId;
        private bool _lastChimneySnapshotHadStatus;

        public event Action<DiscordMessageReference> OnChristmasChimneyStuck;

        private void ObserveChristmasChimneyCooldown(DiscordMessageSnapshot snapshot, bool requestedByEngine = false)
        {
            var owner = ChristmasChimneyReplyParser.ReadCooldownOwner(snapshot);
            var remaining = ChristmasChimneyReplyParser.ReadCooldown(snapshot);
            if (owner == null && !remaining.HasValue) return;
            if (!requestedByEngine && (owner == null ||
                !string.Equals(owner, _chimneyCooldownOwner, StringComparison.OrdinalIgnoreCase))) return;
            if (string.Equals(snapshot.Id, _lastChimneyCooldownSnapshotId, StringComparison.Ordinal) &&
                (_lastChimneySnapshotHadStatus || !remaining.HasValue)) return;
            if (DiscordMessageChronology.GetSequence(snapshot.Id) <
                DiscordMessageChronology.GetSequence(_lastChimneyCooldownSnapshotId)) return;

            if (requestedByEngine && owner != null) _chimneyCooldownOwner = owner;
            _lastChimneyCooldownSnapshotId = snapshot.Id;
            _lastChimneySnapshotHadStatus = remaining.HasValue;

            if (!remaining.HasValue)
            {
                if (!ChristmasChimneyReplyParser.HasCooldownLine(snapshot)) StopChristmasChimney();
                return;
            }

            _chimneyAvailable = true;
            var now = DateTimeOffset.UtcNow;
            var remainingNow = (snapshot.CreatedAtUtc ?? now) + remaining.Value - now;
            _scheduler.Schedule(TrackedCommandKind.ChristmasChimney, remainingNow, _running);
        }

        private void ObserveChristmasChimneyRevision(DiscordMessageSnapshot snapshot)
        {
            if (!_running || !HasSnapshotContentChanged(_lastMessageSnapshot, snapshot)) return;

            ObserveChristmasChimneyCooldown(snapshot);
            _lastMessageSnapshot = snapshot;
        }

        private void StopChristmasChimney()
        {
            _chimneyAvailable = false;
            _scheduler.Stop(TrackedCommandKind.ChristmasChimney);
        }

        private bool CanSendScheduledChristmasChimney() =>
            _chimneyAvailable && !_scheduler.IsScheduled(TrackedCommandKind.ChristmasChimney);

        private async Task SendScheduledChristmasChimneyAsync()
        {
            if (!_chimneyAvailable) return;
            if (_chimneySendPending)
            {
                ScheduleTrackedRetry(TrackedCommandKind.ChristmasChimney);
                return;
            }

            _chimneySendPending = true;
            var outgoingRegistered = false;
            try
            {
                var result = await SendConfirmedCommandWithGuardRecoveryAsync(ChristmasChimneyReplyParser.Command,
                    snapshot =>
                    {
                        outgoingRegistered = true;
                        OnCommandSent?.Invoke(ChristmasChimneyReplyParser.Command, snapshot);
                    });
                if (result.IsConfirmed && _chimneyAvailable)
                {
                    _scheduler.TryScheduleReportedCooldown(TrackedCommandKind.ChristmasChimney,
                        result.ReplyMessage.Text, _running);
                }
            }
            catch (Exception exception)
            {
                ReportSolverInfo("Christmas chimney command failed. " + exception.Message);
            }
            finally
            {
                _chimneySendPending = false;
                if (!outgoingRegistered && CanSendScheduledChristmasChimney())
                    ScheduleTrackedRetry(TrackedCommandKind.ChristmasChimney);
            }
        }

        private void RegisterChristmasChimneyVisit(DiscordMessageSnapshot outgoing)
        {
            var now = DateTimeOffset.UtcNow;
            _chimneyOutgoingId = outgoing.Id;
            _chimneyReplyDeadlineUtc = now + ChimneyReplyWindow;
            if (_chimneyAvailable)
                _scheduler.ScheduleBaseCooldown(TrackedCommandKind.ChristmasChimney, _running);
        }

        private void ObserveChristmasChimneyReply(DiscordMessageSnapshot snapshot)
        {
            var now = DateTimeOffset.UtcNow;
            if (!_running || now > _chimneyReplyDeadlineUtc ||
                !DiscordMessageChronology.IsAfter(snapshot.Id, _chimneyOutgoingId) ||
                !ChristmasChimneyReplyParser.IsStuckReply(snapshot))
            {
                return;
            }

            _chimneyOutgoingId = null;
            var until = (snapshot.CreatedAtUtc ?? now) + ChristmasChimneyReplyParser.StuckDuration;
            if (until <= now) return;

            _commandPause.ExtendUntil(until);
            OnChristmasChimneyStuck?.Invoke(DiscordMessageReference.FromSnapshot(snapshot));
        }
    }
}
