namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassMemberTextAllocationTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GenericFormatting_AllocatesOnlyTheFinalStringAfterWarmup(bool pooled) {
        string parameters = pooled ? string.Join(',', Enumerable.Repeat("List~List~T~~ value", 120)) : "List~T~ value";
        string expectedParameters = pooled ? string.Join(',', Enumerable.Repeat("List<List<T>> value", 120)) : "List<T> value";
        string expected = "+get(" + expectedParameters + ") : List<U>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(ClassMemberGenericTests.Source("+get(" + parameters + ") List~U~"));
        ClassMemberData data = default;
        int members = 0;
        foreach (ClassMember member in document.Descendants<ClassMember>()) {
            data = member.Node.Data<ClassMemberData>();
            members++;
        }
        Assert.Equal(1, members);
        string? actual = null;
        long baseline = Allocations.Measure(() => actual = expected.AsSpan().ToString());
        long formatted = Allocations.Measure(() => actual = ClassMemberText.Read(document, data));
        Assert.True(baseline > 0);
        Assert.Equal(baseline, formatted);
        Assert.Equal(expected, actual);
    }
}
