using Newtonsoft.Json;
using NLog;
using Sdl.Community.DeepLMTProvider.Service;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;

namespace Sdl.Community.DeepLMTProvider.Client
{
    /// <summary>
    /// Client for DeepL's Retrieve languages [BETA] endpoint (V3 API)
    /// Provides enhanced language detection and support information
    /// </summary>
    public class LanguageClientV3
    {
        private const string LanguagesEndpoint = "v3/languages";

        // Session-scoped cache keyed by (product, apiKey, baseUrl).
        // Static lifetime matches Studio's process lifetime, so results persist for the whole session.
        private static readonly Dictionary<(string product, string apiKey), List<LanguageV3Response>> Cache = new();

        private static readonly Logger Logger = Log.GetLogger(nameof(LanguageClientV3));

        private static string BaseUrl => DeepLTranslationProviderClient.ApiBaseUrl;

        public static void ClearCache() => Cache.Clear();

        /// <summary>Gets detailed language information with all features from V3 API.</summary>
        public static async Task<LanguageV3Response> GetLanguageV3InfoAsync(string languageCode, string product, string apiKey)
        {
            if (string.IsNullOrEmpty(languageCode))
                return null;

            try
            {
                var languages = await GetLanguagesByProductAsync(product, apiKey);
                return languages.Find(lang => string.Equals(lang.Lang, languageCode, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Checks if a specific language is supported as source or target for a given product.</summary>
        public static async Task<bool> IsLanguageSupportedAsync(string languageCode, string type, string apiKey, string product = "translate_text")
        {
            if (string.IsNullOrEmpty(languageCode))
                return false;

            try
            {
                var languages = await GetLanguagesByProductAsync(product, apiKey);
                return languages.Exists(lang =>
                    string.Equals(lang.Lang, languageCode, StringComparison.OrdinalIgnoreCase) &&
                    type.ToLowerInvariant() switch
                    {
                        "source" => lang.UsableAsSource,
                        "target" => lang.UsableAsTarget,
                        _ => false
                    });
            }
            catch
            {
                return false;
            }
        }

        private static async Task<List<LanguageV3Response>> FetchFromApiAsync(string product, string apiKey)
        {
            if (string.IsNullOrEmpty(product))
                throw new ArgumentException("Product cannot be null or empty", nameof(product));
            if (string.IsNullOrEmpty(apiKey))
                throw new ArgumentException("API key cannot be null or empty", nameof(apiKey));

            var requestUri = new Uri($"{BaseUrl.TrimEnd('/')}/{LanguagesEndpoint}?resource={product}");

            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.Add("Authorization", $"DeepL-Auth-Key {apiKey}");
            request.Headers.Add("Accept", "application/json");

            try
            {
                var response = await AppInitializer.Client.SendAsync(request);

                Logger.Info($"Request: {requestUri}");
                Logger.Info($"Response Status: {response.StatusCode}");

                response.EnsureSuccessStatusCode();

                var content = await response.Content.ReadAsStringAsync();
                Logger.Info($"Response Content: {content}");

                return JsonConvert.DeserializeObject<List<LanguageV3Response>>(content) ?? new List<LanguageV3Response>();
            }
            catch (HttpRequestException ex)
            {
                Logger.Error(ex, "Failed to retrieve languages from DeepL API");
                throw new InvalidOperationException($"Failed to retrieve languages from DeepL API: {ex.Message}", ex);
            }
            catch (JsonException ex)
            {
                Logger.Error(ex, "Failed to parse language response from DeepL API");
                throw new InvalidOperationException($"Failed to parse language response from DeepL API: {ex.Message}", ex);
            }
        }

        // Returns the cached list for the given product, fetching from the API on the first call.
        private static async Task<List<LanguageV3Response>> GetCachedLanguagesAsync(string product, string apiKey)
        {
            var key = (product, apiKey);
            if (Cache.TryGetValue(key, out var cached))
                return cached;

            var persistentKey = BuildPersistentCacheKey(product, apiKey);
            if (DeepLTranslationCache.Instance.TryGet(persistentKey, out var persistedJson))
            {
                List<LanguageV3Response> persisted = null;
                try
                {
                    persisted = JsonConvert.DeserializeObject<List<LanguageV3Response>>(persistedJson);
                }
                catch (JsonException ex)
                {
                    Logger.Warn(ex, $"Persisted language list for '{product}' is unreadable; fetching live.");
                }

                if (persisted != null)
                {
                    Cache[key] = persisted;
                    return persisted;
                }
            }

            var languages = await FetchFromApiAsync(product, apiKey);

            // Persisted regardless of the UseLocalCache option: that option covers
            // billable translation content, while this is provider metadata the
            // offline path depends on.
            DeepLTranslationCache.Instance.Set(persistentKey, JsonConvert.SerializeObject(languages));

            Cache[key] = languages;
            return languages;
        }

        private static string BuildPersistentCacheKey(string product, string apiKey) =>
            new Trados.LocalCache.CacheKeyBuilder()
                .Add("provider", "deepl")
                .Add("kind", "languages")
                .Add("product", product)
                .Add("apiKey", apiKey)
                .Build();

        private static Task<List<LanguageV3Response>> GetGlossaryLanguagesAsync(string apiKey)
            => GetCachedLanguagesAsync("glossary", apiKey);

        // Routes to the dedicated method for known products; falls back to the cache layer for any future product.
        private static Task<List<LanguageV3Response>> GetLanguagesByProductAsync(string product, string apiKey)
            => product switch
            {
                "translate_text" => GetTranslateTextLanguagesAsync(apiKey),
                "glossary" => GetGlossaryLanguagesAsync(apiKey),
                "style_rules" => GetStyleRulesLanguagesAsync(apiKey),
                _ => GetCachedLanguagesAsync(product, apiKey)
            };

        private static Task<List<LanguageV3Response>> GetStyleRulesLanguagesAsync(string apiKey)
            => GetCachedLanguagesAsync("style_rules", apiKey);

        private static Task<List<LanguageV3Response>> GetTranslateTextLanguagesAsync(string apiKey)
                                                    => GetCachedLanguagesAsync("translate_text", apiKey);
    }

    /// <summary>
    /// Represents a single feature entry in the DeepL V3 language features object
    /// </summary>
    public class LanguageFeature
    {
        [JsonProperty("status")]
        public string Status { get; set; }
    }

    /// <summary>
    /// Response model for DeepL V3 languages endpoint
    /// </summary>
    public class LanguageV3Response
    {
        [JsonProperty("features")]
        public Dictionary<string, LanguageFeature> Features { get; set; }

        [JsonProperty("lang")]
        public string Lang { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("usable_as_source")]
        public bool UsableAsSource { get; set; }

        [JsonProperty("usable_as_target")]
        public bool UsableAsTarget { get; set; }
    }
}