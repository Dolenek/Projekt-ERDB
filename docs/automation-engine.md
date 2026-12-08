# Automation Engine

`EpicRPGBot.UI/BotEngine.cs` is the runtime orchestrator for periodic command sending and chat-triggered reactions. In the three-tab shell it always targets the bot Discord tab, never the player tab or guild tab.

Engine lifecycle:
- `Start()` uses the saved work command for the current area, starts message polling, and waits for the startup `rpg cd` snapshot before scheduling daily/weekly/card-hand/hunt/adventure/training/work/farm/lootbox.
- `Stop()` stops all tracked-command and message timers, including card hand, and marks the engine as stopped.
- `SendImmediateAsync()` is used by the UI to send the initial `rpg cd` after startup polling is armed.
- A fresh `Start Bot` session ignores older channel backlog and begins processing only after the bot's own outgoing startup `rpg cd` message.
- `QueueCooldownSnapshotRequest()` coalesces manual `rpg cd` refresh requests into one pending send while the engine is running.

Timer behavior:
- Tracked-command timers are one-shot timers that are re-armed after the EPIC RPG reply is seen.
- Startup does not send the opening command burst anymore; it schedules each command from the parsed `rpg cd` remaining time and sends immediately only if that command is ready.
- A successful reply starts the next timer from the confirmation time, not from the local send time.
- A reply containing `wait at least ...` schedules a retry using the reported remaining time plus a small buffer.
- The engine processes recent unseen Discord messages in order, so event posts are not skipped when a normal command result lands right after them.
- Hunt and adventure use `rpg hunt` and `rpg adv` by default. The saved hardcore toggle changes them to `rpg hunt h` and `rpg adv h`, including during `Initialize`.
- When the saved post-hunt/adventure healing toggle is enabled, every confirmed normal or hardcore hunt/adventure is followed by `rpg heal`. The heal uses reply confirmation and the shared send lane; `Initialize` applies the same rule.
- Daily uses `rpg daily`.
- Weekly uses `rpg weekly`.
- Training uses `rpg tr`.
- Work uses the saved per-area command text for the current area.
- Farm runs when the saved area is `>= 4`, or earlier if `Ascended` is enabled in settings.
- Lootbox uses `rpg buy ed lb`.
- Card hand uses `rpg card hand` and runs the complete interactive game while holding the global send lane; see [Card hand automation](card-hand-automation.md).
- Message timer polls the last Discord message every 2 seconds and runs the reaction rules.

Command send behavior:
- Commands are sent through the bot tab chat client.
- All bot-originated sends share one global send lane with a 1-second gap between commands.
- Event replies take the next send slot ahead of queued commands. Before a regular send, the engine checks recent messages for prompts that arrived while the command was waiting.
- `rpg ...` commands are not considered complete when the composer clears; the bot waits for the outgoing command to appear in chat and then for a newer reply authored by `EPIC RPG` before the next command can enter the lane.
- Real command sends retry up to 3 times when outgoing registration or the EPIC RPG reply is missing, and later `rpg ...` commands stay blocked behind that retry loop.
- If an observed EPIC RPG reply says `end your previous command`, the engine stops immediately instead of continuing to queue automation behind a stuck command state.
- Quick-time/event prompt answers, including training prompt answers, and bot status/help text still use the fast path and do not wait for an EPIC RPG follow-up reply.
- Bunny catch prompts and post-training pet prompts also use the fast path: the engine parses the `Happiness` / `Hunger` stats from the EPIC RPG message, sends one computed raw reply, and clears the interactive lock after the send attempt finishes.
- The right-side cooldown panel starts all automated tracked cooldowns when the EPIC RPG confirmation reply is received, without waiting for the next `rpg cd`; card hand uses a 24-hour fallback.
- Tracked replies remain eligible even when EPIC RPG appends inline command suggestions such as `--> rpg easter` to the same result message.
- Message-triggered reactions are deduped by Discord message id, so repeated observations of the same prompt do not resend `LURE`, `CUT`, training answers, or similar one-shot replies.
- When a confirmed `rpg tr` reply is a recognized training prompt, the engine resolves the answer from the rendered message body, prefers clicking the matching button, and falls back to typing.
- When a bunny or supported pet prompt is recognized, the engine answers automatically from the rendered message body and logs the chosen reply with a `[pet]` prefix.
- If a training prompt cannot be solved safely, the engine skips it, logs a `[training]` warning through the UI, and raises a desktop notification.
- If a bunny or supported pet prompt is malformed or the reply send fails, the engine raises a `[pet]` warning and shows a desktop notification.
- When the UI parses a fresh `rpg cd` snapshot or a time-cookie reduction, the engine resyncs all automated tracked timers, including card hand, from the tracked cooldown panel and clears stale pending replies.
- Successful sends raise `OnCommandSent`, which is what drives the Console view and the hunt counter.
- Confirmed `rpg ...` replies raise `OnCommandConfirmed`, which is what drives tracked cooldown starts in the UI.

Seasonal automation is described in [Christmas chimney automation](christmas-chimney.md),
[Christmas snowball fight](christmas-snowball-fight.md), and
[The Presentient encounter](christmas-presentient.md).

Reaction behavior currently implemented:
- `TEST` replies with a timestamp.
- `BOT HELP` prints the work/farm help lines.
- `STOP` stops timers.
- A standalone player `START` sends `rpg cd`, then waits for the cooldown snapshot and reinitializes scheduling from it.
- `CHANGE WORK ...` switches the work command and acknowledges the change.
- `CHANGE FARM ...` switches the farm command and acknowledges the change.
- `BOT FARMING` starts farm-only sending if farm is not already running.
- The zombie horde hunt prompt is answered with `fight`; other event phrases such as megarace boost, epic tree, megalodon, raining coins, NPC trade, lootbox summoning, and legendary boss use their configured one-line responses.
- Bunny catch prompts are handled before the generic phrase-based event responses.
- Quiz challenge prompts are tracked as an active alert state: the first detection shows a full alert, reminders are rate-limited to once every 10 seconds, and the alert clears when the `Everything seems fine ... keep playing` message is seen.
- While the challenge window is open, the engine pauses regular outgoing sends on the shared send lane, not just scheduled tracked commands.
- That clear message also resumes tracked timers immediately and cancels the active puzzle solve attempt.

Special cases:
- Coin and NPC prompts respond with the first matching option already present in the message text.
- Some event replies are sent directly and intentionally do not raise `OnCommandSent`, matching the current behavior.
- Guard/puzzle detection still pauses timers, attempts the solve flow, and resumes timers afterward; the first alert still switches back to the bot tab before showing the notification if the player tab was selected.
