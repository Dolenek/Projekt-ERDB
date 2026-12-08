using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using EpicRPGBot.UI.Bunny;
using EpicRPGBot.UI.CardHand;
using EpicRPGBot.UI.Models;
using EpicRPGBot.UI.Services;
using EpicRPGBot.UI.Training;
using Microsoft.Web.WebView2.Wpf;

namespace EpicRPGBot.UI
{
    public sealed partial class BotEngine
    {
        private const int GlobalCommandGapMs = 1000;

        private readonly IDiscordChatClient _chatClient;
        private readonly PuzzleSolverService _puzzleSolver;
        private readonly ConfirmedCommandSender _confirmedCommandSender;
        private readonly DispatcherTimer _checkMessageTimer;
        private readonly GuardIncidentTracker _guardIncidentTracker;
        private readonly InteractivePromptGate _interactivePromptGate = new InteractivePromptGate();
        private readonly MessageReactionGate _messageReactionGate = new MessageReactionGate();
        private readonly TrackedCommandScheduler _scheduler;
        private readonly CommandSendPause _commandPause;
        private readonly SemaphoreSlim _sendGate = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _stopCancellation = new CancellationTokenSource();
        private readonly BunnyPromptParser _bunnyPromptParser = new BunnyPromptParser();
        private readonly BunnyCatchPlanBuilder _bunnyCatchPlanBuilder = new BunnyCatchPlanBuilder();
        private readonly int _farmCooldown;
        private readonly bool _farmEnabled;
        private readonly TrainingPromptParser _trainingPromptParser = new TrainingPromptParser();
        private readonly Func<CardHandSettingsSnapshot> _cardHandSettingsProvider;
        private readonly ICardHandDecisionEngine _cardHandDecisionEngine;
        private readonly CardHandPromptParser _cardHandPromptParser = new CardHandPromptParser();
        private readonly CardHandMessageSelector _cardHandMessageSelector = new CardHandMessageSelector();

        private string _hunt = "rpg hunt";
        private string _adventure = "rpg adv";
        private string _training = "rpg tr";
        private string _work;
        private string _farm = "rpg farm";
        private string _lootbox = "rpg buy ed lb";
        private string _lastMessageId = string.Empty;
        private string _previousMessageId = string.Empty;
        private string _previousMessageText = string.Empty;
        private DiscordMessageSnapshot _lastMessageSnapshot;
        private DiscordMessageSnapshot _previousMessageSnapshot;
        private string _startupCutoffMessageId = string.Empty;
        private int _queuedCooldownSnapshot;
        private bool _running;
        private bool _healAfterHuntAndAdventure;
        private bool _awaitingStartupCooldownSnapshot;
        private bool _awaitingStartupMessageCutoff;
        private DateTime _lastCommandSentUtc = DateTime.MinValue;

        public BotEngine(WebView2 web, string workCommand, bool farmEnabled, int huntCooldown, int workCooldown, int farmCooldown, int lootboxCooldown)
            : this(new DiscordChatClient(web), workCommand, farmEnabled, huntCooldown, 61000, 61000, workCooldown, farmCooldown, lootboxCooldown)
        {
        }

        public BotEngine(WebView2 web, string workCommand, bool farmEnabled, int huntCooldown, int adventureCooldown, int workCooldown, int farmCooldown, int lootboxCooldown)
            : this(new DiscordChatClient(web), workCommand, farmEnabled, huntCooldown, adventureCooldown, 61000, workCooldown, farmCooldown, lootboxCooldown)
        {
        }

        public BotEngine(IDiscordChatClient chatClient, string workCommand, bool farmEnabled, int huntCooldown, int workCooldown, int farmCooldown, int lootboxCooldown)
            : this(chatClient, workCommand, farmEnabled, huntCooldown, 61000, 61000, workCooldown, farmCooldown, lootboxCooldown)
        {
        }

        public BotEngine(
            IDiscordChatClient chatClient,
            string workCommand,
            bool farmEnabled,
            int huntCooldown,
            int adventureCooldown,
            int trainingCooldown,
            int workCooldown,
            int farmCooldown,
            int lootboxCooldown,
            Func<CardHandSettingsSnapshot> cardHandSettingsProvider = null,
            ICardHandDecisionEngine cardHandDecisionEngine = null,
            bool useHardcoreHuntAndAdventure = false,
            bool healAfterHuntAndAdventure = false)
        {
            _chatClient = chatClient ?? throw new ArgumentNullException(nameof(chatClient));
            _commandPause = (chatClient as DiscordChatClient)?.CommandPause ?? new CommandSendPause();
            _puzzleSolver = new PuzzleSolverService(_chatClient);
            _confirmedCommandSender = new ConfirmedCommandSender(_chatClient);
            _guardIncidentTracker = new GuardIncidentTracker();
            _cardHandSettingsProvider = cardHandSettingsProvider ?? (() => CardHandSettingsSnapshot.Default);
            _cardHandDecisionEngine = cardHandDecisionEngine ?? new SampledExpectimaxDecisionEngine();
            _cardHandAutomationEnabled = _cardHandSettingsProvider().AutoPlayEnabled;
            _work = NormalizeWorkCommand(workCommand);
            UpdateHuntAndAdventureCommands(useHardcoreHuntAndAdventure);
            UpdateHealAfterHuntAndAdventure(healAfterHuntAndAdventure);
            _farmCooldown = farmCooldown;
            _farmEnabled = farmEnabled;
            _scheduler = new TrackedCommandScheduler(farmEnabled, _cardHandSettingsProvider().AutoPlayEnabled, huntCooldown, adventureCooldown, trainingCooldown, workCooldown, farmCooldown, lootboxCooldown, OnTrackedTimerElapsedAsync);
            _checkMessageTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(2)
            };

            _checkMessageTimer.Tick += async (sender, args) => await CheckLastMessageForEventsAsync();
        }

        public bool IsRunning => _running;

        public event Action OnEngineStarted;
        public event Action OnEngineStopped;
        public event Action<string, DiscordMessageSnapshot> OnCommandSent;
        public event Action<string, DiscordMessageSnapshot> OnCommandConfirmed;
        public event Action<GuardAlertNotification> OnGuardNotification;
        public event Action<string, DiscordMessageReference> OnBunnyInfo;
        public event Action<string, DiscordMessageReference> OnBunnyAlert;
        public event Action<string, DiscordMessageReference> OnTrainingAlert;
        public event Action<string, DiscordMessageReference> OnCardHandAlert;
        public event Action<string, DiscordMessageReference> OnCardHandInfo;
        public event Action<DiscordMessageSnapshot> OnMessageSeen;
        public event Action<string, DiscordMessageReference> OnSolverInfo;

        public void Start()
        {
            if (_running)
            {
                return;
            }

            _running = true;
            _guardIncidentTracker.Reset();
            _guardedCommandRecovery.Reset();
            ResetGuardMessageTracking();
            _interactivePromptGate.Reset();
            _messageReactionGate.Reset();
            _christmasEventScanAfterId = null;
            _awaitingStartupCooldownSnapshot = true;
            _awaitingStartupMessageCutoff = true;
            _startupCutoffMessageId = string.Empty;
            _checkMessageTimer.Start();
            OnEngineStarted?.Invoke();
        }

        public void Stop()
        {
            if (!_running)
            {
                return;
            }

            _running = false;
            _queuedCooldownSnapshot = 0;
            _interactivePromptGate.Reset();
            _messageReactionGate.Reset();
            _awaitingStartupCooldownSnapshot = false;
            _awaitingStartupMessageCutoff = false;
            _startupCutoffMessageId = string.Empty;
            _guardIncidentTracker.Reset();
            _guardedCommandRecovery.Reset();
            ResetGuardMessageTracking();
            _puzzleSolver.Dispose();
            _stopCancellation.Cancel();
            _scheduler.StopAll();
            _scheduler.ClearPending();
            _checkMessageTimer.Stop();
            OnEngineStopped?.Invoke();
        }

        public async Task StopAsync()
        {
            Stop();
            await WaitForSendLaneIdleAsync();
            if (_chatClient is DiscordChatClient chatClient) await chatClient.WaitForComposerIdleAsync();
        }

        public bool QueueCooldownSnapshotRequest()
        {
            if (!_running || Interlocked.Exchange(ref _queuedCooldownSnapshot, 1) == 1)
            {
                return false;
            }

            _ = SendQueuedCooldownSnapshotAsync();
            return true;
        }

        public bool TryInitializeFromCooldownSnapshot(
            TimeSpan? dailyRemaining,
            TimeSpan? weeklyRemaining,
            TimeSpan? huntRemaining,
            TimeSpan? adventureRemaining,
            TimeSpan? trainingRemaining,
            TimeSpan? workRemaining,
            TimeSpan? farmRemaining,
            TimeSpan? lootboxRemaining,
            TimeSpan? cardHandRemaining = null)
        {
            if (!_running || !_awaitingStartupCooldownSnapshot)
            {
                return false;
            }

            _awaitingStartupCooldownSnapshot = false;
            ApplyTrackedCooldownSnapshot(dailyRemaining, weeklyRemaining, huntRemaining, adventureRemaining, trainingRemaining, workRemaining, farmRemaining, lootboxRemaining, cardHandRemaining);
            return true;
        }

        public void SyncTrackedCooldowns(
            TimeSpan? dailyRemaining,
            TimeSpan? weeklyRemaining,
            TimeSpan? huntRemaining,
            TimeSpan? adventureRemaining,
            TimeSpan? trainingRemaining,
            TimeSpan? workRemaining,
            TimeSpan? farmRemaining,
            TimeSpan? lootboxRemaining,
            TimeSpan? cardHandRemaining = null)
        {
            if (!_running)
            {
                return;
            }

            ApplyTrackedCooldownSnapshot(dailyRemaining, weeklyRemaining, huntRemaining, adventureRemaining, trainingRemaining, workRemaining, farmRemaining, lootboxRemaining, cardHandRemaining);
        }

        private void ApplyTrackedCooldownSnapshot(
            TimeSpan? dailyRemaining,
            TimeSpan? weeklyRemaining,
            TimeSpan? huntRemaining,
            TimeSpan? adventureRemaining,
            TimeSpan? trainingRemaining,
            TimeSpan? workRemaining,
            TimeSpan? farmRemaining,
            TimeSpan? lootboxRemaining,
            TimeSpan? cardHandRemaining)
        {
            _scheduler.ClearPending();
            ScheduleFromRemaining(TrackedCommandKind.Daily, dailyRemaining);
            ScheduleFromRemaining(TrackedCommandKind.Weekly, weeklyRemaining);
            ScheduleFromRemaining(TrackedCommandKind.CardHand, cardHandRemaining);
            ScheduleFromRemaining(TrackedCommandKind.Hunt, huntRemaining);
            ScheduleFromRemaining(TrackedCommandKind.Adventure, adventureRemaining);
            ScheduleFromRemaining(TrackedCommandKind.Training, trainingRemaining);
            ScheduleFromRemaining(TrackedCommandKind.Work, workRemaining);
            ScheduleFromRemaining(TrackedCommandKind.Farm, farmRemaining);
            ScheduleFromRemaining(TrackedCommandKind.Lootbox, lootboxRemaining);
        }

        private void ScheduleFromRemaining(TrackedCommandKind kind, TimeSpan? remaining)
        {
            _scheduler.Schedule(kind, remaining.HasValue && remaining.Value > TimeSpan.Zero ? remaining.Value : TimeSpan.Zero, _running);
        }

        private async Task CheckLastMessageForEventsAsync()
        {
            try
            {
                await ProcessIncomingMessagesAsync();
            }
            catch
            {
            }
        }

        private async Task ProcessIncomingMessagesAsync()
        {
            var snapshots = await _chatClient.GetRecentMessagesAsync(8);
            if (snapshots == null || snapshots.Count == 0)
            {
                return;
            }

            var startIndex = 0;
            if (!string.IsNullOrEmpty(_lastMessageId))
            {
                for (var i = 0; i < snapshots.Count; i++)
                {
                    if (string.Equals(snapshots[i].Id, _lastMessageId, StringComparison.Ordinal))
                    {
                        ObserveChristmasChimneyRevision(snapshots[i]);
                        startIndex = i + 1;
                        break;
                    }
                }
            }
            else if (_awaitingStartupMessageCutoff)
            {
                return;
            }
            else if (!string.IsNullOrWhiteSpace(_startupCutoffMessageId))
            {
                var cutoffIndex = -1;
                for (var i = 0; i < snapshots.Count; i++)
                {
                    if (string.Equals(snapshots[i].Id, _startupCutoffMessageId, StringComparison.Ordinal))
                    {
                        cutoffIndex = i;
                        break;
                    }
                }

                if (cutoffIndex < 0)
                {
                    return;
                }

                _lastMessageId = _startupCutoffMessageId;
                _startupCutoffMessageId = string.Empty;
                startIndex = cutoffIndex + 1;
            }

            for (var i = startIndex; i < snapshots.Count; i++)
            {
                var snapshot = snapshots[i];
                if (snapshot == null || string.IsNullOrWhiteSpace(snapshot.Id) || string.Equals(snapshot.Id, _lastMessageId, StringComparison.Ordinal))
                {
                    continue;
                }

                ProcessObservedSnapshot(snapshot, true);
            }

            ObserveRecentChristmasEvents(snapshots);
        }

        private static string NormalizeWorkCommand(string workCommand)
        {
            return string.IsNullOrWhiteSpace(workCommand) ? "rpg chop" : workCommand.Trim();
        }

        internal void ArmStartupMessageCutoff(DiscordMessageSnapshot outgoingMessage)
        {
            var messageId = outgoingMessage?.Id ?? string.Empty;
            if (string.IsNullOrWhiteSpace(messageId))
            {
                return;
            }

            _startupCutoffMessageId = messageId;
            _christmasEventScanAfterId = messageId;
            _awaitingStartupMessageCutoff = false;
        }

        internal async Task EnsureStartupMessageCutoffAsync()
        {
            if (!_awaitingStartupMessageCutoff && !string.IsNullOrWhiteSpace(_startupCutoffMessageId))
            {
                return;
            }

            var latest = await _chatClient.GetLatestMessageAsync();
            var messageId = latest?.Id ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(messageId))
            {
                _startupCutoffMessageId = messageId;
                if (string.IsNullOrEmpty(_christmasEventScanAfterId)) _christmasEventScanAfterId = messageId;
            }

            _awaitingStartupMessageCutoff = false;
        }
    }
}
