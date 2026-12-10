using System;
using System.IO;
using System.Linq;
using LanguageMappingProvider;
using LanguageWeaverProvider.LanguageMappingProvider;
using Xunit;

namespace LanguageWeaverProviderTests.UnitTests
{
    public class LanguageMappingDefaultsTests
    {
        [Theory]
        [InlineData("sr-Cyrl-RS", "src")]
        [InlineData("sr-Cyrl-ME", "src")]
        [InlineData("sr-Latn-RS", "srp")]
        [InlineData("nb-NO", "nor")]
        [InlineData("nn-NO", "nor")]
        [InlineData("pa-IN", "pan")]
        [InlineData("fil-PH", "fil")]
        [InlineData("es-MX", "esm")]
        [InlineData("en-GB", "ene")]
        [InlineData("nl-BE", "nlf")]
        [InlineData("nl-SR", "dut")]
        [InlineData("pt-AO", "por")]
        [InlineData("prs-AF", "fad")]
        [InlineData("hi-x-bh-SDL", "bih")]
        [InlineData("ml-x-su-SDL", "sun")]
        public void NewDatabase_GetsLanguageWeaverCodeForStudioLanguage(string tradosCode, string expectedLanguageCode)
        {
            var pluginName = "lwdefaults" + Guid.NewGuid().ToString("N");
            LanguageMappingDatabase database = null;
            try
            {
                database = new LanguageMappingDatabase(pluginName, DatabaseControl.GetLanguageCodes());

                Assert.Equal(expectedLanguageCode, database.GetMappedLanguages().Single(x => x.TradosCode == tradosCode).LanguageCode);
            }
            finally
            {
                database?.Dispose();
                File.Delete(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Trados AppStore", "Language Mapping Provider", pluginName + "data.sqlite3"));
            }
        }
    }
}
