using FluentAssertions;
using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;
using Moq;

namespace Iats.Modules.Wab.UnitTests;

public class WabSchemaServiceTests
{
    [Theory]
    [InlineData("app_sales", true)]
    [InlineData("app_hr_2", true)]
    [InlineData("AppSales", false)]
    [InlineData("1app", false)]
    [InlineData("pg_custom", false)]
    [InlineData("wab_meta", false)]
    [InlineData("information_schema", false)]
    [InlineData("", false)]
    public void IsValidSchemaName_ValidatesPostgreSqlAndReservedRules(string name, bool expected)
    {
        WabIdentifierRules.IsValidSchemaName(name, out _).Should().Be(expected);
    }

    [Fact]
    public async Task GetConnectionsAsync_WhenNoConnectionExists_SeedsDefaultConnection()
    {
        var repo = new Mock<IWabSchemaRepository>();
        var defaultConnProvider = new Mock<IWabDefaultConnectionProvider>();

        WabDatabaseConnection? addedConnection = null;
        var callCount = 0;

        repo.Setup(r => r.GetConnectionsAsync(true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++callCount == 1 || addedConnection is null ? [] : [addedConnection]);
        repo.Setup(r => r.AddConnectionAsync(It.IsAny<WabDatabaseConnection>(), It.IsAny<CancellationToken>()))
            .Callback<WabDatabaseConnection, CancellationToken>((c, _) => addedConnection = c)
            .Returns(Task.CompletedTask);
        repo.Setup(r => r.GetConnectionByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => addedConnection);

        defaultConnProvider.Setup(p => p.GetDefaultDevConnectionMetadata())
            .Returns(new WabDefaultConnectionMetadata("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default"));

        var sut = new WabSchemaService(repo.Object, defaultConnProvider.Object);

        var result = await sut.GetConnectionsAsync();

        addedConnection.Should().NotBeNull();
        result.Should().ContainSingle(c => c.ConnectionName == "pg_core_dev" && c.DatabaseName == "iats");
        repo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
