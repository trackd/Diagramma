namespace Diagramma.Text;

/// <summary>Receives styled runs of text; implemented by host renderers (terminal, pager, markdown).</summary>
public interface ITextSink {
    void Append(ReadOnlySpan<char> text, TextStyle style);
}
