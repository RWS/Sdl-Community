using System.Collections.Generic;
using LanguageWeaverProvider.Model;
using LanguageWeaverProvider.ViewModel;
using Xunit;

namespace LanguageWeaverProviderTests.UnitTests
{
    public class ParentCodeModelFallbackTests
    {
        private static PairModel Model(string source, string target)
            => new() { Name = $"{source}{target}_generic", SourceLanguageId = source, TargetLanguageId = target };

        [Fact]
        public void NoModelForRegionalTargetCode_UsesParentCulturesModel()
        {
            var accountModels = new List<PairModel> { Model("eng", "spa") };

            var models = PairMappingViewModel.GetModels(accountModels, "eng", "esm", "en-US", "es-MX");

            Assert.Equal("engspa_generic", Assert.Single(models).Name);
        }

        [Fact]
        public void ModelForRegionalTargetCode_WinsOverParentCulturesModel()
        {
            var accountModels = new List<PairModel> { Model("eng", "spa"), Model("eng", "esm") };

            var models = PairMappingViewModel.GetModels(accountModels, "eng", "esm", "en-US", "es-MX");

            Assert.Equal("engesm_generic", Assert.Single(models).Name);
        }
    }
}
