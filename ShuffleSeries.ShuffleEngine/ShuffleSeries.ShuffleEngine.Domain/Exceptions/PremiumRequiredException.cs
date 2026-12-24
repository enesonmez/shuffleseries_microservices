using ShuffleSeries.Shared.Core.Exceptions;

namespace ShuffleSeries.ShuffleEngine.Domain.Exceptions;

public sealed class PremiumRequiredException()
    : ForbiddenException("This shuffle option is available to Premium members only.", "PREMIUM_REQUIRED");
