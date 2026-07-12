using System;

namespace GuitarTrainer.Domain.Services
{
    /// <summary>
    /// Pure geometry for laying out a guitar fretboard (no WPF dependency so it
    /// can be unit-tested). Fret spacing follows a realistic decreasing ratio.
    /// </summary>
    public class FretboardGeometry
    {
        private const double Ratio = 0.97;
        private const int StringCount = 6;

        private readonly double _width;
        private readonly double _height;
        private readonly int _fretCount;

        private readonly double _leftMargin = 24;   // room for string labels + open-string dots
        private readonly double _rightMargin = 12;
        private readonly double _topMargin = 14;
        private readonly double _bottomMargin = 14;
        private readonly double _openOffset = 14;

        public FretboardGeometry(double width, double height, int fretCount = 12)
        {
            _width = width;
            _height = height;
            _fretCount = fretCount;
        }

        /// <summary>X of the fret line for <paramref name="fret"/>; FretX(0) is the nut.</summary>
        public double FretX(int fret)
        {
            double usable = _width - _leftMargin - _rightMargin;
            double denom = 1 - Math.Pow(Ratio, _fretCount);
            return _leftMargin + usable * (1 - Math.Pow(Ratio, fret)) / denom;
        }

        /// <summary>Y of a string; string 1 (high E) at top, string 6 at bottom.</summary>
        public double StringY(int stringNumber)
        {
            double spacing = (_height - _topMargin - _bottomMargin) / (StringCount - 1);
            return _topMargin + (stringNumber - 1) * spacing;
        }

        /// <summary>Center of a note dot; fretted dots sit between fret lines, open dots just left of the nut.</summary>
        public (double X, double Y) NotePosition(int stringNumber, int fret)
        {
            double y = StringY(stringNumber);
            double x = fret <= 0
                ? FretX(0) - _openOffset
                : (FretX(fret - 1) + FretX(fret)) / 2.0;
            return (x, y);
        }
    }
}
