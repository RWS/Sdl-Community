using System.Globalization;
using Sdl.Community.XLIFF.Manager.FileTypeSupport.SDLXLIFF;
using Sdl.FileTypeSupport.Framework.BilingualApi;
using Trados.Community.Toolkit.LanguagePlatform;
using Trados.Community.Toolkit.LanguagePlatform.Models;
using Xunit;

namespace XLIFF.Manager.UnitTests.FileTypeSupport
{
	public class SegmentPairProcessorTests
	{
		[Fact]
		public void GetSegmentPairInfo_TranslatedSegmentPair_ReturnsSourceWordCount()
		{
			// arrange
			var source = CreateSegment("The quick brown fox jumps.");
			var target = CreateSegment("La volpe marrone salta.");
			var processor = new SegmentPairProcessor(
				new Settings(new CultureInfo("en-US"), new CultureInfo("it-IT")), new PathInfo("Studio 2026"));

			// act
			var segmentPairInfo = processor.GetSegmentPairInfo(source, target);

			// assert
			Assert.Equal(5, segmentPairInfo.SourceWordCounts.Words);
		}

		private static ISegment CreateSegment(string text)
		{
			var segmentBuilder = new SegmentBuilder();
			var segment = segmentBuilder.ItemFactory.CreateSegment(segmentBuilder.CreateSegmentPairProperties());
			segment.Add(segmentBuilder.Text(text));
			return segment;
		}
	}
}

