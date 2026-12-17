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
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void TagHandlingEnabled_PlainTextDisablesTagHandling(bool sendPlainText, bool expected)
        {
            // Act: plain text is sent without tag handling, so the setting does not apply
            var enabled = DeepLWindowViewModel.TagHandlingEnabled(sendPlainText);

            // Assert
            Assert.Equal(expected, enabled);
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
