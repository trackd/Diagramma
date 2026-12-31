namespace Diagramma.Shared;

/// <summary>What a character of the input is, now that it is read.</summary>
internal enum TerminalInput {
    /// <summary>It may be the start of an answer: keep it until a later one says so.</summary>
    Held,
    /// <summary>It belongs to an answer, and so do all that are held.</summary>
    Answer,
    /// <summary>The user typed it, and all that are held.</summary>
    Typed,
    /// <summary>The user typed all that are held; this one is held in their place.</summary>
    TypedBefore,
}

/// <summary>
/// Reads what a terminal answers, character by character, and tells it from what the user types at the same time. It touches no console. An answer may come in
/// any number of parts, and what is no answer to <see cref="Terminal.Question"/> changes nothing.
/// </summary>
internal sealed class TerminalAnswers {
    /// <summary>The digits that are read before a sequence is taken for something else.</summary>
    private const int MostHeld = 24;

    private enum Place { Text, Escape, Bracket, Size, Attributes, Command, Picture, PictureEnd }

    private Place _place;
    private int _held, _index, _number, _height;
    private bool _isKittys, _hasSixel;

    /// <summary>Whether the last answer is there: that about the terminal's attributes, which every terminal gives.</summary>
    internal bool IsComplete { get; private set; }

    /// <summary>Whether an answer may still come.</summary>
    internal bool IsOwed { get; set; }

    internal bool ShowsSixel { get; private set; }

    internal bool ShowsKitty { get; private set; }

    /// <summary>In pixels; 0 when the terminal does not say.</summary>
    internal int CellWidth { get; private set; }

    /// <summary>In pixels; 0 when the terminal does not say.</summary>
    internal int CellHeight { get; private set; }

    /// <summary>The time is up: whether what is held was typed, as an Escape key is. If not, it is the first part of an answer, and the rest is still read as one.</summary>
    internal bool EndsTyped() {
        if (_place != Place.Escape)
            return false;
        _place = Place.Text;
        return true;
    }

    /// <summary>Reads the next character.</summary>
    internal TerminalInput Read(char next) {
        switch (_place) {
            case Place.Text:
                return next == '\e' ? Hold(Place.Escape) : TerminalInput.Typed;
            case Place.Escape when next == '[':
                return Hold(Place.Bracket);
            case Place.Escape when next == '_':
                return Hold(Place.Command);
            case Place.Command when next == 'G':
                (_place, _index, _isKittys) = (Place.Picture, 1, true);
                return TerminalInput.Answer;
            case Place.Bracket when next == '?':
                (_place, _index, _number, _hasSixel) = (Place.Attributes, 0, 0, false);
                return TerminalInput.Answer;
            case Place.Bracket when next == '6':
                (_index, _number, _height) = (0, 6, 0);
                return Hold(Place.Size);
            case Place.Size when char.IsAsciiDigit(next) && _held < MostHeld:
                Digit(next);
                return Hold(Place.Size);
            case Place.Size when next == ';' && _index < 2 && _held < MostHeld:
                return Hold(EndOfSize());
            case Place.Size when next == 't' && _index == 2:
                if (_height is > 0 and <= 1000 && _number is > 0 and <= 1000)
                    (CellWidth, CellHeight) = (_number, _height);
                _place = Place.Text;
                return TerminalInput.Answer;
            case Place.Attributes:
                return Attribute(next);
            case Place.Picture or Place.PictureEnd:
                return Picture(next);
        }
        if (next == '\e') {
            (_place, _held) = (Place.Escape, 1);
            return TerminalInput.TypedBefore;
        }
        _place = Place.Text;
        return TerminalInput.Typed;
    }

    private TerminalInput Hold(Place place) {
        _held = place == Place.Escape ? 1 : _held + 1;
        _place = place;
        return TerminalInput.Held;
    }

    /// <summary><c>6;height;width</c>: the first number says what the others are.</summary>
    private Place EndOfSize() {
        if (_index++ == 1)
            _height = _number;
        else if (_number != 6)
            _index = 3; // another report, which no 't' ends here
        _number = 0;
        return Place.Size;
    }

    /// <summary><c>?64;1;4c</c>: the kind of terminal, and then what it can do; 4 is sixel.</summary>
    private TerminalInput Attribute(char next) {
        if (next == '\e')
            return Hold(Place.Escape);
        if (char.IsAsciiDigit(next)) {
            Digit(next);
        }
        else if (next is ';' or 'c') {
            _hasSixel |= _index > 0 && _number == 4;
            (_index, _number) = (_index + 1, 0);
            // Only a 'c' says that these were the attributes.
            if (next == 'c')
                (_place, ShowsSixel, IsComplete, IsOwed) = (Place.Text, _hasSixel, true, false);
        }
        else if (next < ' ') {
            return TerminalInput.Typed;
        }
        else if (next is >= '@' and <= '~') {
            _place = Place.Text;
        }

        return TerminalInput.Answer;
    }

    /// <summary><c>Gi=31;OK</c>, or an error in place of the OK. It ends with an escape and a backslash.</summary>
    private TerminalInput Picture(char next) {
        const string Fine = "Gi=31;OK";
        if ((_place == Place.PictureEnd && next == '\\') || next == '\a') {
            ShowsKitty |= _isKittys && _index == Fine.Length;
            _place = Place.Text;
        }
        else if (next == '\e') {
            _place = Place.PictureEnd;
        }
        else {
            _isKittys = _isKittys && _index < Fine.Length && next == Fine[_index];
            _index = Math.Min(_index + 1, Fine.Length + 1);
            _place = Place.Picture;
        }
        return TerminalInput.Answer;
    }

    private void Digit(char next) => _number = Math.Min((_number * 10) + (next - '0'), 100_000);
}
