using System.Runtime.InteropServices;

namespace Diagramma.Imaging;

/// <summary>
/// Keeps an image on a terminal up to date: draws what is different in a <see cref="PixelScene"/> since the last time, and for
/// sixel sends only the terminal cells whose pixels changed. Other protocols send the whole image when any pixel did. Use one
/// for each image on the screen. Allocates nothing once its buffers are large enough. Not thread-safe.
/// </summary>
/// <remarks>
/// <see cref="RasterOptions.CellWidth"/> × <see cref="RasterOptions.CellHeight"/> must be the terminal's real cell size (times
/// the scale), or the pieces do not line up. Call <see cref="Invalidate"/> when something else has drawn over the image, as
/// when the screen was cleared, scrolled or resized. A smaller image leaves the rest of a larger one for the host to erase.
/// Hosts that use synchronized output (mode 2026) should have it around a frame.
/// </remarks>
public sealed class FrameRenderer {
    private readonly RgbaRaster _image = new(), _piece = new();
    private readonly ColorQuantizer _quantizer = new();
    private readonly ByteBuffer _png = new(0);
    private readonly TileMap _tiles = new();
    private readonly PixelScene.Snapshot _drawn = new();
    private byte[] _before = [];
    private ImageOptions _options = ImageOptions.Default;
    private RasterSettings _raster;
    private (int Width, int Height, int Column, int Row) _place;
    private bool _known, _exact;

    /// <summary>Forgets what is on the screen, so the next frame is sent whole.</summary>
    public void Invalidate() => _known = false;

    /// <summary>How many terminal cells the last frame sent.</summary>
    public int SentCells { get; private set; }

    /// <summary>How many terminal cells the last frame erased before it painted them; only for images with a transparent background.</summary>
    public int ErasedCells { get; private set; }

    /// <summary>The image as it was drawn last.</summary>
    internal RgbaRaster LastRgba => _image;

    /// <summary>
    /// Writes what is needed to make the screen show a scene with its top left corner in a terminal cell. The cursor and text
    /// attributes are put back as they were.
    /// </summary>
    /// <param name="scene">What to show: the same scene after a mark or an update, or another one.</param>
    /// <param name="column">The cell's column, from 0.</param>
    /// <param name="row">The cell's row, from 0.</param>
    /// <param name="output">Where the escape sequences go.</param>
    /// <param name="options">The protocol and options. Changing them sends the whole image.</param>
    /// <returns>False when nothing had to be written.</returns>
    public bool Render(PixelScene scene, int column, int row, IBufferWriter<char> output, ImageOptions? options = null) {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        options ??= ImageOptions.Default;
        ImageRenderer.ThrowIfUnknown(options.Protocol);
        RasterSettings host = options.Raster, raster = scene.Themed(host);
        host.Validate();
        ImageRenderer.ThrowIfOverProfileCap(scene, options, host);
        (int width, int height) = scene.GetSize(raster);
        (int, int, int, int) place = (width, height, column, row);
        bool whole = !_known || _place != place || _options != options || _raster != raster;
        SentCells = 0;
        // What is drawn is only known again when this succeeds.
        _known = false;
        _tiles.Reset(width, height, raster.PixelCellWidth, raster.PixelCellHeight);
        if (whole || scene.Cells is not null) {
            scene.Paint(raster, _image);
            _tiles.Fill();
        }
        else {
            _drawn.Compare(scene, raster.Scale, raster.LineWidth * raster.Scale, _tiles);
            // Many rectangles of a large part cost more than all of it.
            if (_tiles.Count * 3 > _tiles.Columns * _tiles.Rows * 2) {
                scene.Paint(raster, _image);
                _tiles.Fill();
            }
            else if (_tiles.Count > 0) {
                scene.Repaint(raster, _image, _tiles);
            }
        }
        int length = width * height * 4;
        _erase.Reset(width, height, raster.PixelCellWidth, raster.PixelCellHeight);
        ErasedCells = 0;
        if (whole) {
            // What is on the screen there is not known.
            if (raster.Background < 0)
                _erase.Fill();
            if (_before.Length < length)
                _before = new byte[length];
            _image.PixelSpan.CopyTo(_before);
        }
        else if (_tiles.Count > 0) {
            Changed(raster);
        }
        if (scene.Cells is null)
            _drawn.Take(scene);
        bool any = _tiles.Count > 0;
        if (any) {
            output.Write("\e7");
            if (options.Protocol == ImageProtocol.Sixel)
                Pieces(raster, column, row, output);
            else
                Whole(options, raster, column, row, scene.Cells, output);
            output.Write("\e8");
        }
        (_known, _place, _options, _raster) = (true, place, options, raster);
        return any;
    }

    /// <summary>Leaves only the tiles on whose pixels are not what they were, and remembers what they are.</summary>
    private void Changed(in RasterSettings raster) {
        int width = _image.Width, height = _image.Height, columns = _tiles.Columns, rows = _tiles.Rows, across = _tiles.TileWidth * 4;
        ReadOnlySpan<byte> now = _image.PixelSpan;
        // Repainting may have touched tiles around the ones that are on, but not changed them.
        Span<bool> changed = columns <= 1024 ? stackalloc bool[columns] : new bool[columns];
        _changes.Reset(width, height, _tiles.TileWidth, _tiles.TileHeight);
        for (int row = 0; row < rows; row++) {
            changed.Clear();
            bool any = false;
            int end = Math.Min(height, (row + 1) * _tiles.TileHeight);
            for (int y = row * _tiles.TileHeight; y < end; y++) {
                ReadOnlySpan<byte> line = now.Slice(y * width * 4, width * 4);
                Span<byte> old = _before.AsSpan(y * width * 4, width * 4);
                int at = line.CommonPrefixLength(old) & ~3;
                while (at < line.Length) {
                    int column = at / across, next = Math.Min(line.Length, (column + 1) * across);
                    changed[column] = any = true;
                    if (raster.Background < 0 && !_erase[column, row] && ColorQuantizer.Uncovers(MemoryMarshal.Cast<byte, uint>(old[at..next]), MemoryMarshal.Cast<byte, uint>(line[at..next]), raster.QuantizerMatte))
                        _erase.Add(column, row);
                    line[at..next].CopyTo(old[at..next]);
                    at = (next + line[next..].CommonPrefixLength(old[next..])) & ~3;
                }
            }
            for (int column = 0; any && column < columns; column++) {
                if (changed[column])
                    _changes.Add(column, row);
            }
        }
        _tiles.Reset(width, height, _tiles.TileWidth, _tiles.TileHeight);
        for (int row = 0; row < rows; row++) {
            for (int column = 0; column < columns; column++) {
                if (_changes[column, row])
                    _tiles.Add(column, row);
            }
        }
    }

    private readonly TileMap _changes = new(), _erase = new();

    private void Pieces(in RasterSettings raster, int column, int row, IBufferWriter<char> output) {
        List<(int Left, int Top, int Right, int Bottom)> pieces = _tiles.Cover();
        if (pieces is not [(0, 0, int across, int down)] || across != _tiles.Columns || down != _tiles.Rows) {
            bool sent = true;
            foreach ((int left, int top, int right, int bottom) in pieces)
                sent = sent && Piece(raster, column, row, left, top, right, bottom, false, output);
            if (sent)
                return;
            // Colors that are only near the true ones would show beside those on the screen.
            SentCells = 0;
        }
        Piece(raster, column, row, 0, 0, _tiles.Columns, _tiles.Rows, true, output);
    }

    /// <summary>Sends a rectangle of tiles. False when all of the image has its own colors on the screen, and this has too many to.</summary>
    private bool Piece(in RasterSettings raster, int column, int row, int left, int top, int right, int bottom, bool whole, IBufferWriter<char> output) {
        int x = left * _tiles.TileWidth, y = top * _tiles.TileHeight, matte = raster.QuantizerMatte;
        int width = Math.Min(right * _tiles.TileWidth, _image.Width) - x, height = Math.Min(bottom * _tiles.TileHeight, _image.Height) - y;
        Raster? indexed;
        if (whole) {
            indexed = _quantizer.QuantizeExactly(_image, matte);
            _exact = indexed is not null;
            indexed ??= _quantizer.QuantizeKeeping(_image, matte);
        }
        else {
            ReadOnlySpan<uint> pixels = MemoryMarshal.Cast<byte, uint>(_image.PixelSpan);
            Span<uint> piece = MemoryMarshal.Cast<byte, uint>(_piece.Reset(width, height, -1));
            for (int line = 0; line < height; line++)
                pixels.Slice(((y + line) * _image.Width) + x, width).CopyTo(piece.Slice(line * width, width));
            indexed = _exact ? _quantizer.QuantizeExactly(_piece, matte) : _quantizer.QuantizePiece(_piece, matte);
            if (indexed is null)
                return false;
        }
        Erase(column, row, left, top, right, bottom, output);
        SentCells += (right - left) * (bottom - top);
        Move(output, column + left, row + top);
        SixelRenderer.WriteSixel(output, indexed, raster.Foreground);
        return true;
    }

    /// <summary>
    /// Empties the cells of a piece that have pixels to lose. Sixel has no way to delete, and paints nothing where an image is
    /// transparent, so the text under them is erased instead.
    /// </summary>
    private void Erase(int column, int row, int left, int top, int right, int bottom, IBufferWriter<char> output) {
        for (int line = top; line < bottom && _erase.Count > 0; line++) {
            for (int from = left; from < right; from++) {
                if (!_erase[from, line])
                    continue;
                int to = from + 1;
                while (to < right && _erase[to, line])
                    to++;
                // Erasing leaves the background that is set, which the host has back at the end.
                if (ErasedCells == 0)
                    output.Write("\e[0m");
                ErasedCells += to - from;
                Move(output, column + from, row + line);
                Sequence(output, to - from, 'X');
                from = to;
            }
        }
    }

    /// <summary>Sends the image as <see cref="ImageRenderer"/> does: a cell scene fills its rows too, a pixel layout keeps its proportions.</summary>
    private void Whole(ImageOptions options, in RasterSettings raster, int column, int row, TextScene? cells, IBufferWriter<char> output) {
        SentCells = _tiles.Columns * _tiles.Rows;
        Move(output, column, row);
        if (cells is not null && options.Protocol == ImageProtocol.ITerm2 && ImageRenderer.UsesCellRaster(raster)) {
            // As ImageRenderer: the cell rasterizer's image is indexed, and so is its PNG.
            cells.Rasterize(raster.PixelCellWidth, raster.PixelCellHeight, _cells ??= new Raster(), raster.Background);
            ImageRenderer.WriteCellITerm2(output, options, raster, _cells, _png, _tiles.Columns, _tiles.Rows);
            return;
        }
        ImageRenderer.Encode(output, options, raster, _image, _quantizer, _png, _tiles.Columns, cells is not null ? _tiles.Rows : 0);
    }

    private Raster? _cells;

    private static void Move(IBufferWriter<char> output, int column, int row) {
        Span<char> text = output.GetSpan(32);
        text[0] = '\e';
        text[1] = '[';
        int at = 2 + TerminalText.Digits(text[2..], row + 1);
        text[at++] = ';';
        at += TerminalText.Digits(text[at..], column + 1);
        text[at++] = 'H';
        output.Advance(at);
    }

    private static void Sequence(IBufferWriter<char> output, int count, char final) {
        Span<char> text = output.GetSpan(16);
        text[0] = '\e';
        text[1] = '[';
        int at = 2 + TerminalText.Digits(text[2..], count);
        text[at++] = final;
        output.Advance(at);
    }
}
