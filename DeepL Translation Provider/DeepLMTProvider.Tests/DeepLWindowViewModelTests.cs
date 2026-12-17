using System.Linq;
using Sdl.Community.DeepLMTProvider.Model;
using Sdl.Community.DeepLMTProvider.ViewModel;
using Sdl.Core.Globalization;
using Xunit;

namespace DeepLMTProvider.Tests
{
    public class DeepLWindowViewModelTests
    {
        [Theory]
        [InlineData(true, TagFormat.XML, false, false)]
        [InlineData(true, TagFormat.None, false, false)]
        [InlineData(false, TagFormat.XML, true, true)]
        [InlineData(false, TagFormat.HTML, true, true)]
        [InlineData(false, TagFormat.None, true, false)]
        public void TagHandlingControlsEnabled_PlainTextDisablesTagHandlingAndVersion(
            bool sendPlainText, TagFormat tagType, bool expectTagHandling, bool expectVersion)
        {
            // Act: plain text is sent without tag handling, so neither setting applies
            var (tagHandling, version) = DeepLWindowViewModel.TagHandlingControlsEnabled(sendPlainText, tagType);

            // Assert
            Assert.Equal(expectTagHandling, tagHandling);
            Assert.Equal(expectVersion, version);
        }

        [Theory]
        [InlineData("fr-FR", "fr-FR,FR-fr,fr", "fr-CA,de,")]
        [InlineData("de-CH", "de-CH,de", "de-DE,fr")]
        [InlineData("pt-BR", "pt-BR,pt", "pt-PT")]
        [InlineData("zh-TW", "zh-Hant,zh", "zh-Hans")]
        [InlineData("de-AT", "de", "de-CH,de-DE")]
        public void StylesFor_ListsStylesOfTheTargetVariantAndItsRoot(string target, string listed, string hidden)
        {
            // Arrange
            var styles = $"{listed},{hidden}".Split(',').Select(language => new DeepLStyle { Language = language }).ToList();
            styles.Add(DeepLStyle.NoStyle);

            // Act
            var result = DeepLWindowViewModel.StylesFor(new CultureCode(target), styles);

            // Assert
            Assert.Equal(listed.Split(',').Append(null), result.Select(style => style.Language));
        }
    }
}
