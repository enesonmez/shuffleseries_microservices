using Microsoft.AspNetCore.Http;
using ShuffleSeries.Shared.Core.Web.Authentication;

namespace ShuffleSeries.Shared.Core.Tests.Web.Authentication;

public class AccessTokenContextTests
{
    [Fact]
    public void AuthorizationHeader_ShouldBeTheOneOfTheCurrentRequest()
    {
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var context = new AccessTokenContext(accessor);
        context.AuthorizationHeader.Should().BeEmpty();

        accessor.HttpContext.Request.Headers.Authorization = "Bearer abc";

        context.AuthorizationHeader.Should().Be("Bearer abc");
    }

    [Fact]
    public void AuthorizationHeader_OutsideOfARequest_ShouldBeEmpty() =>
        new AccessTokenContext(new HttpContextAccessor { HttpContext = null }).AuthorizationHeader.Should().BeEmpty();
}
