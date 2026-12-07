using Throughline.Modules.Platform.Application.Models;

namespace Throughline.Modules.Platform.Application.DeadLetters;

internal sealed record DiscardDeadLettersResult(IReadOnlyCollection<DiscardedDeadLetterModel> Discards);
