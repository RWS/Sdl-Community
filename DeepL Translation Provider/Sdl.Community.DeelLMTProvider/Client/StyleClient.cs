using Newtonsoft.Json;
using NLog;
using Sdl.Community.DeepLMTProvider.Model;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;

namespace Sdl.Community.DeepLMTProvider.Client
{
    public class StyleClient
    {
        private static readonly Logger Logger = Log.GetLogger(nameof(StyleClient));

        public static Task<List<DeepLStyle>> GetStyles(string apiKey) =>
            GetStyles(path => AppInitializer.Client.SendAsync(new HttpRequestMessage
            {
                Method = HttpMethod.Get,
                RequestUri = new Uri($"{DeepLTranslationProviderClient.ApiBaseUrl}{path}"),
                Headers =
                {
                    { "Authorization", $"DeepL-Auth-Key {apiKey}" },
                },
            }));

        public static async Task<List<DeepLStyle>> GetStyles(Func<string, Task<HttpResponseMessage>> send)
        {
            var allStyles = new List<DeepLStyle>();

            try
            {
                List<DeepLStyle> styles;
                var page = 0;

                do
                {
                    var path = $"/v3/style_rules?page={page}";
                    Logger.Info($"Requesting styles from: {path}");

                    using var response = await send(path);

                    Logger.Info($"Response Status: {response.StatusCode}");

                    if (!response.IsSuccessStatusCode)
                    {
                        var errorContent = await response.Content.ReadAsStringAsync();
                        Logger.Error($"StyleClient failed with {response.StatusCode}: {errorContent}");
                        break;
                    }

                    var content = await response.Content.ReadAsStringAsync();
                    Logger.Info($"Response Content: {content}");

                    styles = JsonConvert.DeserializeObject<StyleRulesResponse>(content).StyleRules ?? [];
                    allStyles.AddRange(styles);
                    page++;
                }
                while (styles.Count > 0);

                Logger.Info($"Loaded {allStyles.Count} styles");
            }
            catch(Exception ex)
            {
                Logger.Error(ex);
            }

            return allStyles;
        }
    }
}