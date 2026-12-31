namespace Diagramma.Rendering;

/// <summary>Receives styled runs of text; implemented by host renderers (terminal, pager, markdown).</summary>
public interface ITextSink {
    /// <summary>Takes the next run of the drawing; a row ends with a <c>\n</c> in the text.</summary>
    /// <param name="text">The characters, which are valid during the call only.</param>
    /// <param name="style">The colours, decoration and link of the run.</param>
    void Append(ReadOnlySpan<char> text, TextStyle style);
}
