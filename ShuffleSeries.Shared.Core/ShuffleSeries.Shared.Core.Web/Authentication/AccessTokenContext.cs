using Microsoft.AspNetCore.Http;
using ShuffleSeries.Shared.Core.Application.Common.Interfaces;

namespace ShuffleSeries.Shared.Core.Web.Authentication;

public sealed class AccessTokenContext(IHttpContextAccessor httpContextAccessor) : IAccessTokenContext
{
    public string AuthorizationHeader => httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString() ?? string.Empty;
}
