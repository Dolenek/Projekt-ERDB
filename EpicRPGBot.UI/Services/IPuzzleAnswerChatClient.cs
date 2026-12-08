using System;
using System.Threading;
using System.Threading.Tasks;

namespace EpicRPGBot.UI.Services
{
    public interface IPuzzleAnswerChatClient
    {
        Task<bool> SendPuzzleAnswerOnceAsync(string answer, Func<bool> incidentIsCurrent,
            Func<CancellationToken, Task> waitForSendGapAsync, CancellationToken cancellationToken);
    }
}
