using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Imaging.Security;

/// <summary><see cref="SecurityProfile.AllowedHosts"/>: which URLs it keeps, and that it holds in each output.</summary>
public sealed class AllowedHostsTests {
    private static readonly HostList s_hosts = HostList.Of(["contoso.com", "*.fabrikam.com", "xn--bcher-kva.de", "10.0.0.1", "localhost"]);

    [Theory]
    [InlineData("https://contoso.com")]
    [InlineData("http://contoso.com/a?b=c#d")]
    [InlineData("HTTPS://CONTOSO.COM/")]
    [InlineData("https://contoso.com:8443/")]
    [InlineData("https://contoso.com:/")]
    [InlineData("https://contoso.com./")]
    [InlineData("https://contoso.com?a@evil.com")]
    [InlineData("https://contoso.com/@evil.com")]
    [InlineData("https://www.fabrikam.com/")]
    [InlineData("https://a.b.fabrikam.com/")]
    [InlineData("https://xn--bcher-kva.de/")]
    [InlineData("https://10.0.0.1/")]
    [InlineData("http://localhost:5000/")]
    [InlineData("/docs/page")]
    [InlineData("../page?u=https://evil.com")]
    [InlineData("page?u=https%3A%2F%2Fevil.com")]
    [InlineData("#part")]
    public void AUrlOfTheList_IsKept(string url) => Assert.NotNull(SvgLinks.Check(url, relativeOnly: false, s_hosts));

    [Theory]
    [InlineData("https://evil.com/")]
    [InlineData("https://contoso.com.evil.com/")]
    [InlineData("https://evilcontoso.com/")]
    [InlineData("https://www.contoso.com/")]
    [InlineData("https://fabrikam.com/")]
    [InlineData("https://.fabrikam.com/")]
    [InlineData("https://evilfabrikam.com/")]
    [InlineData("https://contoso.com@evil.com/")]
    [InlineData("https://contoso.com:80@evil.com/")]
    [InlineData("https://user@contoso.com/")]
    [InlineData("https://evil.com\\@contoso.com/")]
    [InlineData("https://contoso.com\\@evil.com/")]
    [InlineData("https://contoso.com\\.evil.com/")]
    [InlineData("https:\\\\evil.com/")]
    [InlineData("https:contoso.com")]
    [InlineData("https:/contoso.com")]
    [InlineData("https:///contoso.com")]
    [InlineData("https://")]
    [InlineData("https://:80/")]
    [InlineData("//evil.com/")]
    [InlineData("//contoso.com/")]
    [InlineData("/\t/evil.com")]
    [InlineData("/\\evil.com")]
    [InlineData("ht\ntps://evil.com/")]
    [InlineData("https://ev\til.com/")]
    [InlineData("https://contoso.com../")]
    [InlineData("https://contoso.com:80a/")]
    [InlineData("https://contoso.com%2eevil.com/")]
    [InlineData("https://contoso%2ecom/")]
    [InlineData("https://contoso.com%40evil.com/")]
    [InlineData("https://contoso.com%00.evil.com/")]
    [InlineData("https://contoso.com&#46;evil.com/")]
    [InlineData("https://contoso.com#46;evil.com/")]
    [InlineData("https://contoso.com&sol;@evil.com/")]
    [InlineData("https&colon;//evil.com/")]
    // A Cyrillic o, a full-width c, another script's full stop, a soft hyphen, and the Kelvin sign for the k of fabrikam.
    [InlineData("https://cont\u043eso.com/")]
    [InlineData("https://\uff43ontoso.com/")]
    [InlineData("https://contoso\u3002com/")]
    [InlineData("https://con\u00adtoso.com/")]
    [InlineData("https://www.fabri\u212aam.com/")]
    [InlineData("https://b\u00fccher.de/")]
    [InlineData("https://xn--contso-gdf.com/")]
    [InlineData("https://[::1]/")]
    [InlineData("https://[::ffff:10.0.0.1]/")]
    [InlineData("https://167772161/")]
    [InlineData("https://0x0a.0.0.1/")]
    [InlineData("https://10.1/")]
    [InlineData("mailto:a@contoso.com")]
    [InlineData("javascript:alert(1)")]
    public void AnyOtherUrl_IsDropped(string url) => Assert.Null(SvgLinks.Check(url, relativeOnly: false, s_hosts));

    [Fact]
    public void Mail_IsAnEntryOfItsOwn() {
        Assert.NotNull(SvgLinks.Check("MAILTO:a@evil.com", relativeOnly: false, HostList.Of(["mailto:"])));
        Assert.Null(SvgLinks.Check("mailto:a@evil.com", relativeOnly: true, HostList.Of(["mailto:"])));
        Assert.Null(SvgLinks.Check("https://mailto:/", relativeOnly: false, HostList.Of(["mailto:"])));
        Assert.Null(SvgLinks.CheckImage("mailto:a@evil.com", relativeOnly: false, HostList.Of(["mailto:"])));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("*")]
    [InlineData("*.")]
    [InlineData("*.*.com")]
    [InlineData("a.*.com")]
    [InlineData("*contoso.com")]
    [InlineData("http://x")]
    [InlineData("contoso.com/")]
    [InlineData("contoso.com:80")]
    [InlineData("contoso.com.")]
    [InlineData(".contoso.com")]
    [InlineData("a..com")]
    [InlineData("user@contoso.com")]
    [InlineData(" contoso.com")]
    [InlineData("b\u00fccher.de")]
    [InlineData("[::1]")]
    [InlineData("10.1")]
    [InlineData("010.0.0.1")]
    [InlineData("0x7f.1")]
    [InlineData("*.0.0.1")]
    [InlineData(null)]
    public void AnEntryThatIsNoHost_IsRefused(string? entry) =>
        Assert.Throws<ArgumentException>(() => new SecurityProfile { AllowedHosts = ["contoso.com", entry!] });

    [Fact]
    public void Profiles_AreEqualByWhatTheyAllow_AndKeepTheirOwnList() {
        string[] given = ["b.com", "A.com", "a.com"];
        SecurityProfile profile = SecurityProfile.Strict with { AllowedHosts = given };
        given[0] = "evil.com";
        Assert.Equal(["a.com", "b.com"], profile.AllowedHosts!);
        SecurityProfile same = SecurityProfile.Strict with { AllowedHosts = ["a.com", "b.com"] };
        Assert.Equal(same, profile);
        Assert.Equal(same.GetHashCode(), profile.GetHashCode());
        Assert.NotEqual(SecurityProfile.Strict, profile);
        Assert.NotEqual(SecurityProfile.Strict with { AllowedHosts = [] }, SecurityProfile.Strict);
        Assert.Contains("AllowedHosts = [a.com, b.com]", profile.ToString(), StringComparison.Ordinal);
        Assert.Equal(same, SecurityProfile.Strict.With(new System.Collections.Hashtable { ["AllowedHosts"] = new object[] { "b.com", "a.com" } }));
        Assert.Equal(["a.com"], SecurityProfile.Strict.With(new System.Collections.Hashtable { ["AllowedHosts"] = "a.com" }).AllowedHosts!);
        Assert.Throws<ArgumentException>(static () => SecurityProfile.Strict.With(new System.Collections.Hashtable { ["AllowedHosts"] = new object[] { 1 } }));
        Assert.Throws<ArgumentException>(static () => SecurityProfile.Strict.With(new System.Collections.Hashtable { ["AllowedHosts"] = 1 }));
    }

    private const string Source = """
        flowchart LR
        A["a"] --> B["b"] --> C["c"] --> D["<a href='https://evil.com/label'>x</a> <a href='https://contoso.com/label'>y</a>"]
        click A href "https://evil.com/a"
        click B href "https://contoso.com/b"
        click C href "/c"
        """;

    private static string Svg(PixelScene scene, SecurityProfile? output = null, SvgOptions? svg = null) =>
        new ImageRenderer().RenderSvg(scene, new ImageOptions { Security = output, Svg = svg ?? new() });

    [Fact]
    public void EachOutput_HasTheListedLinksAlone() {
        SecurityProfile listed = new() { AllowedHosts = ["contoso.com"] };
        PixelScene open = MermaidDiagram.Arrange(Source), under = MermaidDiagram.Arrange(Source, new PixelLayoutOptions { Security = listed });
        Assert.Contains("evil.com/a", Svg(open), StringComparison.Ordinal);
        // The profile of the drawing, that of the writer, and both; KeepUncheckedLinks is on.
        foreach (string svg in (string[])[Svg(under), Svg(open, listed), Svg(under, listed), MermaidDiagram.ToSvg(Source, layout: new PixelLayoutOptions { Security = listed })]) {
            Assert.DoesNotContain("evil.com/", svg, StringComparison.Ordinal);
            Assert.Contains("href=\"https://contoso.com/b\"", svg, StringComparison.Ordinal);
            Assert.Contains("href=\"/c\"", svg, StringComparison.Ordinal);
        }
        Assert.Equal(Svg(open).Contains("contoso.com/label\"", StringComparison.Ordinal), Svg(under).Contains("contoso.com/label\"", StringComparison.Ordinal));
        Assert.Equal(["https://contoso.com/b", "/c"], under.Parts.Where(static p => p.Link is not null).Select(static p => p.Link!.Url));
    }

    [Fact]
    public void TwoProfiles_AllowWhatBothAllow() {
        PixelScene scene = MermaidDiagram.Arrange(Source, new PixelLayoutOptions { Security = new() { AllowedHosts = ["contoso.com", "*.fabrikam.com"] } });
        Assert.DoesNotContain("contoso.com/b", Svg(scene, new() { AllowedHosts = ["evil.com"] }), StringComparison.Ordinal);
        Assert.DoesNotContain("evil.com/", Svg(scene, new() { AllowedHosts = ["evil.com"] }), StringComparison.Ordinal);
        Assert.Contains("contoso.com/b", Svg(scene, new() { AllowedHosts = ["contoso.com", "evil.com"] }), StringComparison.Ordinal);
        Assert.DoesNotContain("href", Svg(scene, new() { Links = LinkPolicy.None }), StringComparison.Ordinal);
        HostList both = HostList.Both(HostList.Of(["a.com", "*.b.com"]), HostList.Of(["x.b.com", "c.com"]))!;
        Assert.True(both.Allows("https://x.b.com"));
        Assert.All(["https://a.com", "https://y.b.com", "https://c.com"], url => Assert.False(both.Allows(url)));
    }

    private sealed class Asked : IDiagramImageResolver {
        public List<string> Urls { get; } = [];
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image) {
            Urls.Add(reference.ToString());
            image = default;
            return false;
        }
    }

    [Theory]
    [InlineData(ReferencePolicy.Any)]
    [InlineData(ReferencePolicy.Checked)]
    public void Images_AreAskedForFromTheListedHostsAlone(ReferencePolicy references) {
        const string images = """
            flowchart LR
            A@{ img: "https://evil.com/a.png", label: "a", w: 60, h: 60 }
            B@{ img: "https://contoso.com/b.png", label: "b", w: 60, h: 60 }
            C@{ img: "/c.png", label: "c", w: 60, h: 60 }
            D@{ img: "file:///etc/passwd", label: "d", w: 60, h: 60 }
            """;
        var asked = new Asked();
        _ = MermaidDiagram.Arrange(images, new PixelLayoutOptions { ImageResolver = asked, Security = new() { References = references, AllowedHosts = ["contoso.com"] } });
        Assert.Equal(["/c.png", "https://contoso.com/b.png"], asked.Urls.Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ALabelsImage_IsWrittenForAListedHostAlone() {
        const string labels = "flowchart LR\nA[\"<img src='https://evil.com/a.png' width='20' height='20'/>\"] --> B[\"<img src='https://contoso.com/b.png' width='20' height='20'/>\"]";
        PixelScene open = MermaidDiagram.Arrange(labels, new PixelLayoutOptions { ImageLabels = true });
        Assert.Contains("href=\"https://evil.com/a.png\"", Svg(open), StringComparison.Ordinal);
        string svg = Svg(open, new() { AllowedHosts = ["contoso.com"] });
        Assert.DoesNotContain("evil.com", svg.Replace("&lt;", "", StringComparison.Ordinal).Split("href=\"").Skip(1).Aggregate("", static (all, part) => all + part.Split('"')[0]), StringComparison.Ordinal);
        Assert.Contains("href=\"https://contoso.com/b.png\"", svg, StringComparison.Ordinal);
    }
}
