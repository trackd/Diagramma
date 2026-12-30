namespace Diagramma.Rendering.Geometry;

internal readonly record struct Sector(int X, int Y, int Width, int Height, double StartAngle,
    double SweepAngle, TextColor Color, string Label, double Value);

internal readonly struct SectorGeometry {
    private readonly Sector _sector;
    private readonly double _startX;
    private readonly double _startY;
    private readonly double _endX;
    private readonly double _endY;

    internal SectorGeometry(Sector sector) {
        _sector = sector;
        (_startY, _startX) = Math.SinCos(sector.StartAngle);
        (_endY, _endX) = Math.SinCos(sector.StartAngle + sector.SweepAngle);
    }

    internal bool Contains(double x, double y) {
        double rx = (_sector.Width - 1) / 2.0;
        double ry = (_sector.Height - 1) / 2.0;
        double dx = (x - _sector.X - rx) / rx;
        double dy = (y - _sector.Y - ry) / ry;
        if (_sector.SweepAngle <= 0 || (dx * dx) + (dy * dy) > 1.000001)
            return false;
        if (_sector.SweepAngle >= Math.Tau - 0.000001)
            return true;
        bool afterStart = (_startX * dy) - (_startY * dx) >= -0.000001;
        bool beforeEnd = (dx * _endY) - (dy * _endX) >= -0.000001;
        return _sector.SweepAngle <= Math.PI ? afterStart && beforeEnd : afterStart || beforeEnd;
    }
}
