# Discord WebView Lifecycle

Discord tabs create WebView2 sessions on first use. The selected tab uses the
normal memory target while the window is open. Minimizing the window switches
it to low until the window is restored. Off-screen sessions request the low memory target, which
keeps JavaScript and network activity available for automation. The runtime
decides how much memory it can reclaim. If the runtime cannot set a target, the
account's Console shows a warning and the session continues working.

Activity rules apply independently to every account:

- `Bot` stays active while selected, while its engine runs, or while a workflow
  holds a lease.
- `Player` stays loaded for five minutes after switching tabs on the same
  account. Returning within that time cancels eviction and reuses the same
  document, including scroll position and unsent text. Leaving the account
  releases its Player immediately, even when another tab was selected. At
  most one unselected Player can be retained across the application.
- The currently selected optional browser tab stays active for manual use.
- `Dungeon` and `Duel` workflows hold their tab active until the workflow has
  completed, failed, or finished cancellation, including while running in the
  background.
- The Guild watcher holds its tab active only when its `Active` setting is on and
  its channel URL and trigger text form a valid configuration.

Each reason is tracked independently. Removing one reason does not close a tab
that still has another reason. Once the last reason disappears and any Player
grace period ends, the session disposes the WebView2. Reopening creates a new WebView2 with
the account's persistent profile, so Discord reloads while authentication
cookies remain available. The session restores its last valid URL, or uses the
tab's configured initial URL on first activation.

Background engines and workflows use a loaded 1152 × 648 off-screen host to
limit rendering costs. They keep rendering so Chromium can run page timers
at their normal cadence. Only an idle Player is hidden during its five-minute
grace period. Selecting a tab moves the same WebView2 into the full-size host.
Closing the application cancels any pending eviction.

All accounts use one WebView2 user-data folder and separate `ProfileName`
values. Tabs for one account share cookies; different accounts remain isolated
while sharing the browser environment and its common process resources.

The Discord status reflects browser initialization for the selected account.
Tab loading failures are shown in the tab and written to that account's Console.
Leaving and selecting a failed tab retries its activation without affecting other
accounts.
