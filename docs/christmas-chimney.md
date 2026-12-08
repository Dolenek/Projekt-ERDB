# Christmas chimney automation

While the bot engine is running, it reads the `Christmas chimney cooldown` line
from confirmed `rpg cd` replies and subsequent cooldown sheets for the same
player. Reply matching waits for the cooldown sheet if another EPIC RPG reply
appears first. The internal command scheduler sends `rpg xmas chimney` as
soon as the normal send lane is available for a ready mark or the parsed
countdown expires. A cooldown sheet without the seasonal line clears the schedule.

Each registered visit schedules the next visit after three hours. An EPIC RPG
reply with `wait at least` adjusts the timer to the reported remaining time.
The fixed cooldown requires no measurement through `Initialize`.

If EPIC RPG replies that the player is stuck in the chimney, automation for
that account pauses until five minutes after the reply. Automated text commands
and game button clicks from all of the account's browser tabs wait for the pause.
[EPIC GUARD answers](puzzle-solver.md) can be sent during the pause.
Tracked commands that become due are deferred until the pause expires. Other
accounts continue independently.
