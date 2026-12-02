using Trackwise.Application.Modules.Integrations.Monday.Services;
using Xunit;

namespace Trackwise.Application.Tests.Monday;

public class CompanyNameTests
{
    [Theory]
    [InlineData("Frabelle Market Corp.", "FRABELLE MARKET CORP")]
    [InlineData("Hacienda Macaluan Inc.", "HACIENDA MACALUAN, INC")]
    [InlineData("Global Food Solutions", "global food solutions phils.")]
    public void Same_company_written_differently_has_one_key(string a, string b) =>
        Assert.Equal(CompanyName.Key(a), CompanyName.Key(b));

    [Fact]
    public void Different_companies_differ() =>
        Assert.NotEqual(CompanyName.Key("GNI"), CompanyName.Key("Global Food Solutions"));
}
