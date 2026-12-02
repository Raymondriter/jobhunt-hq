using JobHuntHQ.Services;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class CookieSecurePoliciesTests
{
    [Fact]
    public void ForEnvironment_UsesSameAsRequest_InDevelopment()
    {
        Assert.Equal(CookieSecurePolicy.SameAsRequest, CookieSecurePolicies.ForEnvironment(isDevelopment: true));
    }

    [Fact]
    public void ForEnvironment_UsesAlways_OutsideDevelopment()
    {
        Assert.Equal(CookieSecurePolicy.Always, CookieSecurePolicies.ForEnvironment(isDevelopment: false));
    }
}
