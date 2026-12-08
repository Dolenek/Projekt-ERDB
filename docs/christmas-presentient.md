# The Presentient encounter

When EPIC RPG announces `YOU HAVE ENCOUNTERED THE PRESENTIENT`, the bot replies
with the plain text `throw`. It recognizes the heading with or without the
custom emoji. The ordinary event-message scan also handles a separate grouped
embed or a prompt added after the hunt result. The bot queues one answer per
Discord message and logs the outgoing reply in the Console. The shared event
send lane gives `throw` priority over queued commands such as `rpg farm`.
