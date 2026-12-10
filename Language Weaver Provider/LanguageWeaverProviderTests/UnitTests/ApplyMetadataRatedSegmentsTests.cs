using System.Collections.Generic;
using System.Globalization;
using LanguageWeaverProvider.BatchTask;
using LanguageWeaverProvider.Model;
using Xunit;

namespace LanguageWeaverProviderTests.UnitTests
{
    public class ApplyMetadataRatedSegmentsTests
    {
        private static readonly RatedSegment MexicanSpanishSegment = new() { TargetCultureName = "es-MX", FileName = @"C:\project\es-MX\doc.txt.sdlxliff" };

        private static List<RatedSegment> RatedSegmentsFor(string targetCultureName)
            => ApplyMetadataBatchTask.RatedSegmentsFor(new List<RatedSegment> { MexicanSpanishSegment }, new CultureInfo(targetCultureName), "doc.txt.sdlxliff");

        [Fact]
        public void SegmentTranslatedWithParentCodeModel_IsFoundForItsFile()
        {
            Assert.Same(MexicanSpanishSegment, Assert.Single(RatedSegmentsFor("es-MX")));
        }

        [Fact]
        public void SegmentOfAnotherTargetLanguage_IsNotTaken()
        {
            Assert.Empty(RatedSegmentsFor("es-ES"));
        }
    }
}
