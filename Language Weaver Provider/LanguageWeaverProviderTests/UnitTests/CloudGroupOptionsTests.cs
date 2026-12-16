using LanguageWeaverProvider.Model;
using LanguageWeaverProvider.Model.Options;
using Newtonsoft.Json;
using Xunit;

namespace LanguageWeaverProviderTests.UnitTests
{
    /// <summary>
    /// CRQ-47279: requests are built from the access token alone, and renewal or sign-in replaces that token, so the
    /// group saved with the provider must reach every token the provider holds.
    /// </summary>
    public class CloudGroupOptionsTests
    {
        [Fact]
        public void ReplacedToken_KeepsTheProvidersGroup()
        {
            var options = CreateOptions();

            options.AccessToken = new AccessToken { Token = "renewed" };

            Assert.Equal("group-1", options.AccessToken.GroupId);
        }

        [Fact]
        public void ChangedGroup_ReachesTheCurrentToken()
        {
            var options = CreateOptions();

            options.GroupId = "group-2";

            Assert.Equal("group-2", options.AccessToken.GroupId);
        }

        [Fact]
        public void Group_IsSavedWithTheProvider_NotWithTheSharedToken()
        {
            var options = CreateOptions();

            var restored = JsonConvert.DeserializeObject<TranslationOptions>(JsonConvert.SerializeObject(options));

            Assert.Equal("group-1", restored.GroupId);
            Assert.DoesNotContain("group-1", JsonConvert.SerializeObject(options.AccessToken));
        }

        private static TranslationOptions CreateOptions() => new() { GroupId = "group-1", AccessToken = new AccessToken() };
    }
}