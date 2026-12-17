using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Sdl.Community.DeepLMTProvider.Client;
using Sdl.Community.DeepLMTProvider.Model;
using Sdl.Community.DeepLMTProvider.Studio;
using Sdl.Core.Globalization;
using Xunit;

namespace DeepLMTProvider.Tests
{
    public class DeepLTranslationProviderClientTests
    {
        private static Func<string, Task<HttpResponseMessage>> UsageResponses(List<string> probed, params int[] statusCodes)
        {
            var queue = new Queue<int>(statusCodes);
            return baseUrl =>
            {
                probed.Add(baseUrl);
                return Task.FromResult(new HttpResponseMessage((HttpStatusCode)queue.Dequeue()));
            };
        }

        [Fact]
        public async Task ResolveEndpointAsync_KeyAcceptedByDefaultEndpoint_UsesItWithOneProbe()
        {
            // Arrange
            var probed = new List<string>();

            // Act
            var (baseUrl, response) = await DeepLTranslationProviderClient.ResolveEndpointAsync(UsageResponses(probed, 200));

            // Assert
            Assert.Equal("https://api.deepl.com", baseUrl);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(new[] { "https://api.deepl.com" }, probed);
        }

        [Fact]
        public async Task ResolveEndpointAsync_KeyRejectedByDefaultEndpoint_TriesUsThenJp()
        {
            // Arrange: a Japan-region account; DeepL answers 403 on every other region
            var probed = new List<string>();

            // Act
            var (baseUrl, response) = await DeepLTranslationProviderClient.ResolveEndpointAsync(UsageResponses(probed, 403, 403, 200));

            // Assert
            Assert.Equal("https://api-jp.deepl.com", baseUrl);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(new[] { "https://api.deepl.com", "https://api-us.deepl.com", "https://api-jp.deepl.com" }, probed);
        }

        [Fact]
        public async Task ResolveEndpointAsync_KeyRejectedEverywhere_ReturnsDefaultEndpointAndTheRejection()
        {
            // Arrange: an invalid key
            var probed = new List<string>();

            // Act
            var (baseUrl, response) = await DeepLTranslationProviderClient.ResolveEndpointAsync(UsageResponses(probed, 403, 403, 403));

            // Assert: the settings window still shows "Authorization failed"
            Assert.Equal("https://api.deepl.com", baseUrl);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal(3, probed.Count);
        }

        // A failed probe says nothing about the key's region: caching it would pin a
        // regional account to the default endpoint for the whole Studio session.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ApiBaseUrl_ProbeFailedWhenKeyWasSet_ProbesAgainOnNextUse(bool networkError)
        {
            // Arrange: the probe fails when the key is set, then a Japan-region account answers
            var failed = false;
            var regional = UsageResponses(new List<string>(), 403, 403, 200);
            DeepLTranslationProviderClient.UsageProbe = baseUrl =>
            {
                if (failed) return regional(baseUrl);
                failed = true;
                if (networkError) throw new HttpRequestException("No such host is known.");
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            };

            // Act
            var setKeyError = Record.Exception(() => DeepLTranslationProviderClient.ApiKey = "key");
            var afterFailure = DeepLTranslationProviderClient.ApiBaseUrl;

            // Assert: a network error still surfaces when the key is set, as before
            Assert.Equal(networkError, setKeyError is HttpRequestException);
            Assert.Equal("https://api-jp.deepl.com", afterFailure);
        }

        [Fact]
        public void ApiBaseUrl_NewApiKey_DoesNotKeepTheOldKeysEndpoint()
        {
            // Arrange: the old key resolved to the US region
            DeepLTranslationProviderClient.UsageProbe = UsageResponses(new List<string>(), 403, 456);
            DeepLTranslationProviderClient.ApiKey = "us-key";

            // Act: the new key's probe fails, so its region is still unknown
            DeepLTranslationProviderClient.UsageProbe = UsageResponses(new List<string>(), 503, 403, 403, 403);
            DeepLTranslationProviderClient.ApiKey = "other-key";

            // Assert
            Assert.Equal("https://api.deepl.com", DeepLTranslationProviderClient.ApiBaseUrl);
        }

        // Only 403 means "account in another region"; any other answer comes from the key's own region.
        [Theory]
        [InlineData(456)] // quota exceeded
        [InlineData(500)]
        public async Task ResolveEndpointAsync_AnswerOtherThanForbidden_StopsAtThatEndpoint(int status)
        {
            // Arrange
            var probed = new List<string>();

            // Act
            var (baseUrl, response) = await DeepLTranslationProviderClient.ResolveEndpointAsync(UsageResponses(probed, status, 200, 200));

            // Assert
            Assert.Equal("https://api.deepl.com", baseUrl);
            Assert.Equal(status, (int)response.StatusCode);
            Assert.Single(probed);
        }

        [Theory]
        [InlineData("fr-FR", "fr-FR", "fr-FR")]
        [InlineData("de-CH", "de-CH", "de-CH")]
        [InlineData("zh-TW", "zh", "ZH-HANT")]
        [InlineData("zh-TW", null, "ZH-HANT")]
        public void GetTargetLanguage_StyleOfAVariant_SendsThatVariant(string target, string styleLanguage, string expected)
        {
            // Arrange
            var languagePairOptions = new LanguagePairOptions { SelectedStyle = new DeepLStyle { Language = styleLanguage } };
            var settings = DeepLMtTranslationProviderLanguageDirection.BuildSettings(new DeepLTranslationOptions(), languagePairOptions);

            // Act
            var language = DeepLTranslationProviderClient.GetTargetLanguage(new CultureCode(target), settings);

            // Assert
            Assert.Equal(expected, language);
        }
    }
}
