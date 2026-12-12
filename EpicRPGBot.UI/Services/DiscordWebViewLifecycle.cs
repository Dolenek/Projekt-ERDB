#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;

namespace EpicRPGBot.UI.Services
{
    internal sealed class DiscordWebViewLifecycle<TWebView> : IDisposable
        where TWebView : class
    {
        private readonly Func<TWebView> _createWebView;
        private readonly Func<TWebView, string, CancellationToken, Task> _initializeWebViewAsync;
        private readonly Func<TWebView, bool> _isWebViewReady;
        private readonly Func<TWebView, string> _readCurrentUrl;
        private readonly Action<TWebView> _releaseWebView;
        private readonly Func<string> _initialUrlProvider;
        private readonly Action<TWebView, bool>? _applySelection;
        private readonly Func<TimeSpan, CancellationToken, Task> _delay;
        private CancellationTokenSource? _idleCancellation;
        private bool? _appliedSelection;
        private readonly DiscordWebViewDemandTracker _demandTracker =
            new DiscordWebViewDemandTracker();
        private readonly SemaphoreSlim _lifecycleGate = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _lifetimeCancellation = new CancellationTokenSource();
        private bool _disposed;

        public DiscordWebViewLifecycle(
            Func<TWebView> createWebView,
            Func<TWebView, string, CancellationToken, Task> initializeWebViewAsync,
            Func<TWebView, bool> isWebViewReady,
            Func<TWebView, string> readCurrentUrl,
            Action<TWebView> releaseWebView,
            Func<string> initialUrlProvider,
            Action<TWebView, bool>? applySelection = null,
            Func<TimeSpan, CancellationToken, Task>? delay = null)
        {
            _createWebView = createWebView ?? throw new ArgumentNullException(nameof(createWebView));
            _initializeWebViewAsync = initializeWebViewAsync ??
                throw new ArgumentNullException(nameof(initializeWebViewAsync));
            _isWebViewReady = isWebViewReady ?? throw new ArgumentNullException(nameof(isWebViewReady));
            _readCurrentUrl = readCurrentUrl ?? throw new ArgumentNullException(nameof(readCurrentUrl));
            _releaseWebView = releaseWebView ?? throw new ArgumentNullException(nameof(releaseWebView));
            _initialUrlProvider = initialUrlProvider ?? throw new ArgumentNullException(nameof(initialUrlProvider));
            _applySelection = applySelection;
            _delay = delay ?? Task.Delay;
        }

        public TWebView? Current { get; private set; }

        public bool HasDemand => _demandTracker.HasDemand;

        public bool IsSelected =>
            _demandTracker.GetCount(DiscordWebViewActivityReason.Selected) > 0;

        internal string LastUrl { get; private set; } = string.Empty;
        internal Task IdleExpiration { get; private set; } = Task.CompletedTask;

        public async Task SetDemandAsync(
            DiscordWebViewActivityReason reason,
            bool isRequired,
            CancellationToken cancellationToken = default,
            bool retainWhenIdle = false)
        {
            await _lifecycleGate.WaitAsync(cancellationToken);
            try
            {
                ThrowIfDisposed();
                _demandTracker.Set(reason, isRequired);
                if (HasDemand)
                {
                    await EnsureActiveAsync(cancellationToken);
                }
                else if (retainWhenIdle && reason == DiscordWebViewActivityReason.Selected &&
                         Current != null && _isWebViewReady(Current))
                {
                    if (_idleCancellation == null)
                    {
                        _idleCancellation = new CancellationTokenSource();
                        IdleExpiration = ExpireIdleAsync(_idleCancellation.Token);
                    }
                }
                else
                {
                    ReleaseCurrentWebView();
                }
                ApplySelection();
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        public async Task AcquireAsync(
            DiscordWebViewActivityReason reason,
            CancellationToken cancellationToken = default)
        {
            await _lifecycleGate.WaitAsync(cancellationToken);
            try
            {
                ThrowIfDisposed();
                _demandTracker.Add(reason);
                try
                {
                    await EnsureActiveAsync(cancellationToken);
                    ApplySelection();
                }
                catch
                {
                    _demandTracker.Remove(reason);
                    if (!HasDemand)
                    {
                        ReleaseCurrentWebView();
                    }

                    throw;
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        public async Task ReleaseAsync(DiscordWebViewActivityReason reason)
        {
            await _lifecycleGate.WaitAsync();
            try
            {
                _demandTracker.Remove(reason);
                if (!HasDemand)
                {
                    ReleaseCurrentWebView();
                }
                else
                {
                    ApplySelection();
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _lifetimeCancellation.Cancel();
            _demandTracker.Clear();
            if (_lifecycleGate.Wait(0))
            {
                try { ReleaseCurrentWebView(); }
                finally { _lifecycleGate.Release(); }
            }
            else
            {
                _ = DisposeAfterPendingOperationAsync();
            }
        }

        private async Task EnsureActiveAsync(CancellationToken cancellationToken)
        {
            CancelIdleExpiration();
            var currentWebView = Current;
            if (currentWebView != null && _isWebViewReady(currentWebView))
            {
                return;
            }

            ReleaseCurrentWebView();
            var newWebView = _createWebView() ??
                throw new InvalidOperationException("The Discord WebView factory returned null.");
            Current = newWebView;
            try
            {
                using (var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken,
                    _lifetimeCancellation.Token))
                {
                    await _initializeWebViewAsync(
                        newWebView,
                        ResolveInitialUrl(),
                        linkedCancellation.Token);
                }
            }
            catch
            {
                ReleaseCurrentWebView();
                throw;
            }
        }

        private void ApplySelection()
        {
            if (Current == null || _appliedSelection == IsSelected) return;
            _applySelection?.Invoke(Current, IsSelected);
            _appliedSelection = IsSelected;
        }

        private async Task ExpireIdleAsync(CancellationToken token)
        {
            // Preserve the WPF dispatcher context. A new demand can win the gate
            // even after the delay has elapsed, so check the token inside too.
            try
            {
                await _delay(TimeSpan.FromMinutes(5), token);
                await _lifecycleGate.WaitAsync(token);
                try
                {
                    if (!token.IsCancellationRequested && !_disposed && !HasDemand)
                        ReleaseCurrentWebView();
                }
                finally
                {
                    _lifecycleGate.Release();
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning("Discord WebView expiration failed: " + ex);
            }
        }

        private void CancelIdleExpiration()
        {
            var cancellation = _idleCancellation;
            _idleCancellation = null;
            cancellation?.Cancel();
            cancellation?.Dispose();
        }

        private string ResolveInitialUrl()
        {
            return string.IsNullOrWhiteSpace(LastUrl)
                ? _initialUrlProvider()?.Trim() ?? string.Empty
                : LastUrl;
        }

        private void ReleaseCurrentWebView()
        {
            CancelIdleExpiration();
            _appliedSelection = null;
            var webView = Current;
            if (webView == null)
            {
                return;
            }

            RememberCurrentUrl(webView);
            Current = null;
            _releaseWebView(webView);
        }

        private void RememberCurrentUrl(TWebView webView)
        {
            try
            {
                var currentUrl = _readCurrentUrl(webView);
                if (Uri.TryCreate(currentUrl, UriKind.Absolute, out _))
                {
                    LastUrl = currentUrl;
                }
            }
            catch
            {
            }
        }

        private async Task DisposeAfterPendingOperationAsync()
        {
            await _lifecycleGate.WaitAsync();
            try { ReleaseCurrentWebView(); }
            finally { _lifecycleGate.Release(); }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(DiscordWebViewLifecycle<TWebView>));
        }
    }
}
