using FluentAssertions;
using Iats.Modules.Wab.Domain;

namespace Iats.Modules.Wab.UnitTests;

public class WabSeedCatalogTests
{
    [Fact]
    public void GetEnvironments_ReturnsFourStandardEnvironments()
    {
        var envs = WabSeedCatalog.GetEnvironments();

        envs.Should().HaveCount(4);
        envs.Select(e => e.Code).Should().ContainInOrder("DEV", "QA", "UAT", "PROD");

        var prod = envs.Single(e => e.Code == "PROD");
        prod.IsProduction.Should().BeTrue();
        prod.RequiresApproval.Should().BeTrue();

        envs.Where(e => e.Code != "PROD").Should().OnlyContain(e => !e.IsProduction && !e.RequiresApproval);
    }

    [Fact]
    public void GetDataTypes_ReturnsTwentyTwoSupportedPostgreSqlTypesWithRules()
    {
        var dataTypes = WabSeedCatalog.GetDataTypes();

        dataTypes.Should().HaveCount(22);
        dataTypes.Select(dt => dt.TypeName).Should().OnlyHaveUniqueItems();

        // Identity rules: only SMALLINT, INTEGER, BIGINT
        dataTypes.Where(dt => dt.SupportsIdentity)
            .Select(dt => dt.TypeName)
            .Should().BeEquivalentTo(["SMALLINT", "INTEGER", "BIGINT"]);

        // Length rules: only CHAR, VARCHAR
        dataTypes.Where(dt => dt.SupportsLength)
            .Select(dt => dt.TypeName)
            .Should().BeEquivalentTo(["CHAR", "VARCHAR"]);

        // Precision & Scale rules: only NUMERIC, DECIMAL
        dataTypes.Where(dt => dt.SupportsPrecision)
            .Select(dt => dt.TypeName)
            .Should().BeEquivalentTo(["NUMERIC", "DECIMAL"]);
        dataTypes.Where(dt => dt.SupportsScale)
            .Select(dt => dt.TypeName)
            .Should().BeEquivalentTo(["NUMERIC", "DECIMAL"]);
    }

    [Fact]
    public void WabDataType_ValidateColumnModifiers_EnforcesTypeRules()
    {
        var byName = WabSeedCatalog.GetDataTypes().ToDictionary(dt => dt.TypeName);

        byName["VARCHAR"].ValidateColumnModifiers(length: 50, precision: null, scale: null, WabIdentityModes.None, out _).Should().BeTrue();
        byName["VARCHAR"].ValidateColumnModifiers(length: null, precision: 10, scale: null, WabIdentityModes.None, out _).Should().BeFalse();

        byName["NUMERIC"].ValidateColumnModifiers(length: null, precision: 12, scale: 2, WabIdentityModes.None, out _).Should().BeTrue();
        byName["NUMERIC"].ValidateColumnModifiers(length: null, precision: 5, scale: 8, WabIdentityModes.None, out _).Should().BeFalse();

        byName["BIGINT"].ValidateColumnModifiers(length: null, precision: null, scale: null, WabIdentityModes.Always, out _).Should().BeTrue();
        byName["UUID"].ValidateColumnModifiers(length: null, precision: null, scale: null, WabIdentityModes.Always, out _).Should().BeFalse();
    }

    [Fact]
    public void WabColumn_Constructor_RejectsNullablePrimaryKey()
    {
        var act = () => new WabColumn(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ordinalPosition: 1,
            columnName: "id",
            displayName: "ID",
            isPrimaryKey: true,
            isNullable: true);

        act.Should().Throw<ArgumentException>();
    }
}
