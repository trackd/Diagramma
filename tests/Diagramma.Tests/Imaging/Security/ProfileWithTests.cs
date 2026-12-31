using Diagramma.Mermaid;
using System.Collections;
using System.Reflection;

namespace Diagramma.Tests.Imaging.Security;

/// <summary><see cref="SecurityProfile.With"/>, and that nobody changes the profile of somebody else.</summary>
public sealed class ProfileWithTests {
    private static readonly Dictionary<string, object> s_values = new() {
        ["MaxSourceLength"] = 7,
        ["AllowedTypes"] = new object[] { "PieChart", DiagramType.Gantt },
        ["MaxOutputLength"] = 8,
        ["MaxRasterPixels"] = 9,
        ["Deadline"] = TimeSpan.FromSeconds(3),
        ["Links"] = "none",
        ["AllowedHosts"] = new object[] { "contoso.com" },
        ["KeepUncheckedLinks"] = false,
        ["KeepCallbacks"] = false,
        ["References"] = ReferencePolicy.None,
        ["UseSourceConfig"] = false,
        ["Bidi"] = "Strip",
    };

    private static IEnumerable<PropertyInfo> Settings() =>
        typeof(SecurityProfile).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(static p => p.SetMethod is { IsPublic: true });

    [Fact]
    public void With_SetsEveryProperty_AndNoOther() {
        // A setting that is added needs a value here, and a line in With.
        Assert.Equal(Settings().Select(static p => p.Name).Order(), s_values.Keys.Order());
        string unknown = Assert.Throws<ArgumentException>(static () => SecurityProfile.Standard.With(new Hashtable { ["MaxLength"] = 1 })).Message;
        Assert.Contains("'MaxLength'", unknown, StringComparison.Ordinal);
        foreach ((string name, object value) in s_values) {
            Assert.Contains(name, unknown, StringComparison.Ordinal);
            SecurityProfile before = SecurityProfile.Standard, after = before.With(new Hashtable { [name.ToLowerInvariant()] = value });
            Assert.Equal(SecurityProfile.Standard, before);
            foreach (PropertyInfo property in Settings())
                Assert.Equal(property.Name != name, Equals(property.GetValue(before), property.GetValue(after)));
        }
    }

    [Fact]
    public void With_KeepsWhatItIsNotGiven() {
        Assert.Equal(SecurityProfile.Strict with { MaxSourceLength = 10_000, Deadline = null }, SecurityProfile.Strict.With(new Hashtable { ["MaxSourceLength"] = 1e4, ["Deadline"] = null }));
        SecurityProfile strict = SecurityProfile.Strict, same = strict.With(new Hashtable());
        Assert.Equal(strict, same);
        Assert.NotSame(strict, same);
    }

    [Theory]
    [InlineData("MaxSourceLength", "10000")]
    [InlineData("MaxSourceLength", 1.5)]
    [InlineData("MaxSourceLength", double.NaN)]
    [InlineData("MaxSourceLength", -1)]
    [InlineData("MaxSourceLength", 3_000_000_000L)]
    [InlineData("MaxSourceLength", null)]
    [InlineData("MaxOutputLength", ulong.MaxValue)]
    [InlineData("MaxRasterPixels", 0)]
    [InlineData("Deadline", 2)]
    [InlineData("Deadline", "2")]
    [InlineData("Links", "Everything")]
    [InlineData("Links", "0")]
    [InlineData("Links", "Mermaid13, None")]
    [InlineData("Links", 0)]
    [InlineData("Links", (LinkPolicy)9)]
    [InlineData("Links", ReferencePolicy.Any)]
    [InlineData("Links", null)]
    [InlineData("KeepCallbacks", "false")]
    [InlineData("KeepCallbacks", 0)]
    [InlineData("KeepCallbacks", null)]
    public void With_RefusesAValueThatIsNotTheSettings(string name, object? value) =>
        Assert.Contains(name, Assert.ThrowsAny<ArgumentException>(() => SecurityProfile.Standard.With(new Hashtable { [name] = value })).Message, StringComparison.Ordinal);

    [Fact]
    public void With_RefusesAKeyThatIsNoName() => Assert.Throws<ArgumentException>(static () => SecurityProfile.Standard.With(new Hashtable { [1] = 1 }));

    [Fact]
    public void AReadyMadeProfile_IsNotChangedByWhoSetsAPropertyOfIt() {
        // As PowerShell does with `$p = [SecurityProfile]::Strict; $p.MaxSourceLength = 7`: an init accessor is a setter to it.
        foreach (Func<SecurityProfile> read in (Func<SecurityProfile>[])[static () => SecurityProfile.Standard, static () => SecurityProfile.Strict, static () => SecurityProfile.Stricter]) {
            SecurityProfile taken = read(), before = read() with { };
            typeof(SecurityProfile).GetProperty(nameof(SecurityProfile.MaxSourceLength))!.SetValue(taken, 7);
            Assert.Equal(7, taken.MaxSourceLength);
            Assert.Equal(before, read());
        }
    }
}
