using GuitarTrainer.Domain.Services;
using Xunit;

namespace GuitarTrainer.Domain.Tests
{
    public class FretboardGeometryTests
    {
        private readonly FretboardGeometry _geometry = new(1200, 140, 12);

        [Fact]
        public void FretX_IsMonotonicallyIncreasing()
        {
            for (int f = 1; f <= 12; f++)
                Assert.True(_geometry.FretX(f) > _geometry.FretX(f - 1), $"FretX({f}) should exceed FretX({f - 1})");

            Assert.True(_geometry.FretX(12) <= 1200);
            Assert.True(_geometry.FretX(12) > 1200 * 0.9);
        }

        [Fact]
        public void FretSpacing_Decreases()
        {
            double first = _geometry.FretX(1) - _geometry.FretX(0);
            double last = _geometry.FretX(12) - _geometry.FretX(11);
            Assert.True(first > last);
        }

        [Fact]
        public void StringY_OrderedTopToBottom()
        {
            Assert.True(_geometry.StringY(1) < _geometry.StringY(6));

            double spacing = _geometry.StringY(2) - _geometry.StringY(1);
            for (int s = 2; s <= 6; s++)
                Assert.Equal(spacing, _geometry.StringY(s) - _geometry.StringY(s - 1), 2);
        }

        [Fact]
        public void NotePosition_OpenString_LeftOfNut()
        {
            Assert.True(_geometry.NotePosition(6, 0).X < _geometry.FretX(0));
        }

        [Fact]
        public void NotePosition_FrettedNote_BetweenFretLines()
        {
            double x = _geometry.NotePosition(3, 5).X;
            Assert.True(x > _geometry.FretX(4));
            Assert.True(x < _geometry.FretX(5));
        }
    }
}
