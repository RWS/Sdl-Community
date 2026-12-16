using LanguageWeaverProvider;
using LanguageWeaverProvider.Model;
using LanguageWeaverProvider.Model.Options;
using LanguageWeaverProvider.Services;
using Xunit;

namespace LanguageWeaverProviderTests.UnitTests
{
    /// <summary>CRQ-47279: groups can be configured differently, so one group must not be served another's cached translation.</summary>
    public class CacheKeyGroupTests
    {
        // Key built by 3.0.19.0 for the same segment; a different one would discard every cached translation on update.
        private const string KeyBeforeGroups = "febb37f602e5213af8f89fa773c8faaa62ea59664ea4d4e029";

        [Fact]
        public void NoGroup_KeepsTheKeyOfEarlierVersions() => Assert.StartsWith(KeyBeforeGroups, BuildKey(null));

        [Fact]
        public void DifferentGroups_HaveDifferentKeys()
        {
            Assert.NotEqual(BuildKey("group-1"), BuildKey("group-2"));
            Assert.NotEqual(BuildKey("group-1"), BuildKey(null));
        }

        private static string BuildKey(string groupId)
        {
            var options = new TranslationOptions { PluginVersion = PluginVersion.LanguageWeaverCloud, GroupId = groupId };
            var pair = new PairMapping { SourceCode = "eng", TargetCode = "ger", SelectedModel = new PairModel { Model = "generic" } };
            var segment = new SegmentSerializer(TestSegmentBuilder.New().Text("Hello").Build(), "eng", "ger");
            return new CachingTranslationEngine(new CloudTranslationEngine(), options).BuildCacheKey(pair, segment);
        }
    }
}