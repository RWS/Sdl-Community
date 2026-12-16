using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using LanguageWeaverProvider.Extensions;
using LanguageWeaverProvider.Model;
using LanguageWeaverProvider.Model.Interface;
using LanguageWeaverProvider.Services.Model;
using LanguageWeaverProvider.Studio.FeedbackController.Model;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NLog;
using System.Net.Mime;

namespace LanguageWeaverProvider.Services
{
    public static class CloudService
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        // Must match the tenant that issued the authorization code in CloudAuth0Config, so both come from
        // the same CloudEnvironment entry.
        private static string Auth0TokenUrl => CloudEnvironment.Current.Auth0TokenUrl;

        public static async Task<bool> RefreshAuth0Token(ITranslationOptions translationOptions)
        {
            var parameters = new Dictionary<string, string>
            {
                { "client_id", CloudEnvironment.Current.Auth0ClientId },
                { "grant_type", "refresh_token" },
                { "refresh_token", translationOptions.AccessToken?.RefreshToken }
            };

            using var httpRequest = new HttpRequestMessage
            {
                Method = HttpMethod.Post,
                RequestUri = new Uri(Auth0TokenUrl),
                Content = new FormUrlEncodedContent(parameters)
            };

            try
            {
                var result = await new HttpClient().SendAsync(httpRequest);

                var content = result.Content.ReadAsStringAsync().Result;

                if (!result.IsSuccessStatusCode)
                {
                    return false;
                }

                translationOptions.AccessToken = MapRefreshedToken(content, translationOptions.AccessToken);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static AccessToken MapRefreshedToken(string auth0Response, AccessToken expiredToken)
        {
            var ssoToken = JsonConvert.DeserializeObject<CloudAuth0Response>(auth0Response);
            return new AccessToken
            {
                Token = ssoToken.AccessToken,
                TokenType = ssoToken.TokenType,
                RefreshToken = ssoToken.RefreshToken ?? expiredToken.RefreshToken,
                ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(ssoToken.ExpiresIn).ToUnixTimeMilliseconds(),
                BaseUri = expiredToken.BaseUri,
                AccountId = expiredToken.AccountId
            };
        }

        public static async Task<bool> AuthenticateSSOUser(ITranslationOptions translationOptions, CloudAuth0Config auth0Config, Uri uri, string selectedRegion)
        {
            try
            {
                var uriParams = uri.PathAndQuery.TrimStart('/');
                var parameters = HttpUtility.ParseQueryString(uriParams);
                var param = HttpUtility.ParseQueryString(uriParams).AllKeys.ToDictionary(x => x, x => parameters[x]);
                param["client_id"] = auth0Config.ClientId;
                param["redirect_uri"] = auth0Config.RedirectUri;
                param["code_verifier"] = auth0Config.CodeVerifier;
                param["grant_type"] = "authorization_code";

                var requestUri = new Uri(Auth0TokenUrl);
                var formUrlEncodedContent = new FormUrlEncodedContent(param);
                using var httpRequest = new HttpRequestMessage()
                {
                    Method = HttpMethod.Post,
                    RequestUri = requestUri,
                    Content = formUrlEncodedContent
                };

                var result = await GetHttpClient().SendAsync(httpRequest);
                var content = result.Content.ReadAsStringAsync().Result;
                //var x = await Service.SendRequest(HttpMethod.Post, formUrlEncodedContent, content: content);
                if (!result.IsSuccessStatusCode)
                {
                    var errorResponse = JsonConvert.DeserializeObject<CloudAuth0Error>(content);
                    ErrorHandling.ShowDialog(null, $"{result.StatusCode} {(int)result.StatusCode}", errorResponse.ToString());
                    return false;
                }

                var ssoToken = JsonConvert.DeserializeObject<CloudAuth0Response>(content);
                translationOptions.AccessToken = new AccessToken
                {
                    Token = ssoToken.AccessToken,
                    TokenType = ssoToken.TokenType,
                    RefreshToken = ssoToken.RefreshToken,
                    ExpiresAt = (long)(DateTime.UtcNow.AddSeconds(ssoToken.ExpiresIn) - new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero)).TotalMilliseconds,
                    BaseUri = new Uri(selectedRegion)
                };

                await SetAccountId(translationOptions, selectedRegion);
                return true;
            }
            catch (Exception ex)
            {
                ex.ShowDialog("Authentication failed", ex.Message, true);
                return false;
            }
        }

        public static async Task<bool> AuthenticateUser(ITranslationOptions translationOptions, AuthenticationType authenticationType, bool showErrors = true)
        {
            try
            {
                var cloudCredentials = translationOptions.CloudCredentials;
                var response = await Authenticate(cloudCredentials, authenticationType);
                if (response.IsSuccessStatusCode)
                {
                    Logger.Log(LogLevel.Info, "Authentication successful.");

                    translationOptions.AccessToken = await response.DeserializeResponse<AccessToken>();
                    translationOptions.AccessToken.BaseUri = new Uri(cloudCredentials.AccountRegion);
                    await SetAccountId(translationOptions, cloudCredentials.AccountRegion, cloudCredentials);
                    return true;
                }

                Logger.Log(LogLevel.Info, "Authentication unsuccessful.");
                var cloudAccountError = await response.DeserializeResponse<CloudAccountError>("status");
                ErrorHandling.ShowDialog(null, $"{response.StatusCode} {(int)response.StatusCode}",
                    $"Code: {cloudAccountError.Code}\nMessage: {cloudAccountError.Description}");
                return false;
            }
            catch (Exception ex)
            {
                var message = $"{ex.Message}. {Environment.StackTrace}.";
                Logger.Log(LogLevel.Error, message);
                if (showErrors) ex.ShowDialog("Authentication failed", message, true);
                return false;
            }
        }

        /// <summary>
        /// Authenticates using the RWS ID session Trados Studio already holds, so the user is not asked to sign
        /// in a second time. Returns <c>false</c> when Studio has no session or the account cannot be resolved.
        /// </summary>
        public static async Task<bool> AuthenticateWithStudioIdentity(ITranslationOptions translationOptions, string selectedRegion, bool showErrors = true)
        {
            try
            {
                var accessToken = StudioIdentityService.CreateAccessToken(selectedRegion);
                if (accessToken is null)
                {
                    Logger.Log(LogLevel.Info, "No Trados sign-in session available to reuse.");
                    if (showErrors)
                    {
                        ErrorHandling.ShowDialog(null, "Authentication failed", PluginResources.Auth_Studio_SignIn_NotSignedIn);
                    }

                    return false;
                }

                var (accountId, _) = await GetSelf(accessToken);
                if (string.IsNullOrEmpty(accountId))
                {
                    // The Trados sign-in is valid but the identity has no Language Weaver account behind it.
                    Logger.Log(LogLevel.Info, "The Trados sign-in has no associated Language Weaver account.");
                    if (showErrors)
                    {
                        ErrorHandling.ShowDialog(null, "Authentication failed", PluginResources.Auth_Studio_SignIn_NoAccount);
                    }

                    return false;
                }

                accessToken.AccountId = accountId;
                translationOptions.AccessToken = accessToken;
                translationOptions.AuthenticationType = AuthenticationType.CloudStudio;
                translationOptions.CloudCredentials ??= new();
                translationOptions.CloudCredentials.AccountRegion = selectedRegion;
                translationOptions.CloudCredentials.AccountId = accountId;
                Logger.Log(LogLevel.Info, "Authentication with the Trados sign-in successful.");
                return true;
            }
            catch (Exception ex)
            {
                var message = $"{ex.Message}. {Environment.StackTrace}.";
                Logger.Log(LogLevel.Error, message);
                if (showErrors) ex.ShowDialog("Authentication failed", message, true);
                return false;
            }
        }

        private static string GetSelfUri(string baseUri, AuthenticationType authenticationType) => authenticationType switch
        {
            AuthenticationType.CloudCredentials => $"{baseUri}v4/accounts/users/self",
            AuthenticationType.CloudAPI => $"{baseUri}v4/accounts/api-credentials/self",
            AuthenticationType.CloudSSO => $"{baseUri}v4/accounts/users/self",
            AuthenticationType.CloudStudio => $"{baseUri}v4/accounts/users/self",
        };

        private static async Task SetAccountId(ITranslationOptions translationOptions, string uri, CloudCredentials cloudCredentials = null)
        {
            var requesturi = GetSelfUri(uri, translationOptions.AuthenticationType);
            var accountId = await GetUserInfo(translationOptions.AccessToken, requesturi, "accountId");
            translationOptions.AccessToken.AccountId = accountId;
            if (cloudCredentials is not null)
            {
                cloudCredentials.AccountId = accountId;
            }
        }

        private static async Task<HttpResponseMessage> Authenticate(CloudCredentials cloudCredentials, AuthenticationType authenticationType)
        {
            Logger.Log(LogLevel.Info,
                $"[Authenticate] start - CloudCredentials: {cloudCredentials}, AuthenticationType: {authenticationType}");

            var requestUri = authenticationType switch
            {
                AuthenticationType.CloudCredentials => $"{cloudCredentials.AccountRegion}v4/token/user",
                AuthenticationType.CloudAPI => $"{cloudCredentials.AccountRegion}v4/token",
                _ => throw new ArgumentOutOfRangeException(nameof(authenticationType), authenticationType, "Unsupported authentication type.")
            };

            var content = GetAuthenticationContent(cloudCredentials, authenticationType);
            var stringContent = new StringContent(content, null, "application/json");

            var response = await Service.SendRequest(HttpMethod.Post, requestUri, content: stringContent);
            return response;
        }

        private static string GetAuthenticationContent(CloudCredentials cloudCredentials, AuthenticationType authenticationType)
        {
            var (idKey, idValue, secretKey, secretValue) = authenticationType switch
            {
                AuthenticationType.CloudCredentials => ("username", cloudCredentials.UserName, "password", cloudCredentials.UserPassword),
                AuthenticationType.CloudAPI => ("clientId", cloudCredentials.ClientID, "clientSecret", cloudCredentials.ClientSecret)
            };

            return $"\r\n{{\r\n    \"{idKey}\": \"{idValue}\",\r\n    \"{secretKey}\": \"{secretValue}\"\r\n}}";
        }

        private static async Task<string> GetUserInfo(AccessToken accessToken, string requestUri, string property)
        {
            var response = await Service.SendRequest(HttpMethod.Get, requestUri, accessToken);
            var accountId = await response.DeserializeResponse<string>(property);
            return accountId;
        }

        /// <summary>
        /// Reads the signed-in user's own Language Weaver account id and role (for example "ADMIN") in a single
        /// request. Either value is <c>null</c> when unavailable — the request failed, or the credential
        /// identifies an application rather than a person, as API-credential logins do.
        /// </summary>
        public static async Task<(string AccountId, string UserRole)> GetSelf(AccessToken accessToken)
        {
            var response = await Service.SendRequest(
                HttpMethod.Get, $"{accessToken.BaseUri}v4/accounts/users/self", accessToken);
            if (!response.IsSuccessStatusCode)
            {
                return (null, null);
            }

            var self = JObject.Parse(await response.Content.ReadAsStringAsync());
            return (self["accountId"]?.ToString(), self["userRole"]?.ToString());
        }

        /// <summary>
        /// Lists the groups the signed-in user or API credential belongs to, ordered by name. Names come from the
        /// account-wide group search; a group it does not name keeps its id as name.
        /// </summary>
        public static async Task<List<CloudGroup>> GetGroups(AccessToken accessToken, AuthenticationType authenticationType)
        {
            const int PageSize = 100;

            var response = await Service.SendRequest(HttpMethod.Get, GetSelfUri(accessToken.BaseUri.AbsoluteUri, authenticationType), accessToken);
            var self = await response.DeserializeResponse<JObject>();
            var groups = self["groups"]?.Select(group => new CloudGroup { Id = (string)group["id"], Name = (string)group["id"] }).ToList() ?? [];
            if (groups.Count < 2)
            {
                return groups;
            }

            // The search is rejected for a user in several groups unless it names one of them; any of them will do.
            var groupToken = accessToken.WithGroup(groups[0].Id);
            var totalCount = 0;
            for (var page = 1; page == 1 || (page - 1) * PageSize < totalCount; page++)
            {
                var requestUri = $"{accessToken.BaseUri}v4/accounts/{accessToken.AccountId}/groups/search?pageNumber={page}&pageSize={PageSize}";
                using var content = new StringContent("{\"searchTerm\":\"\"}", Encoding.UTF8, "application/json");
                var searchResponse = await Service.SendRequest(HttpMethod.Post, requestUri, groupToken, content);
                if (!searchResponse.IsSuccessStatusCode)
                {
                    Logger.Warn($"Could not read the group names: {(int)searchResponse.StatusCode} {searchResponse.ReasonPhrase}.");
                    break;
                }

                var search = await searchResponse.DeserializeResponse<JObject>();
                totalCount = (int?)search["totalCount"] ?? 0;
                foreach (var found in search["groups"] ?? new JArray())
                {
                    var group = groups.FirstOrDefault(g => g.Id == (string)found["id"]);
                    if (group is not null)
                    {
                        group.Name = (string)found["name"];
                    }
                }
            }

            return [.. groups.OrderBy(group => group.Name, StringComparer.CurrentCultureIgnoreCase)];
        }

        public static async Task<List<T>> GetResources<T>(AccessToken accessToken, CloudResources resource)
        {
            const string LanguagePairsEndPoint = "subscriptions/language-pairs";
            const string LanguagePairsProperty = "languagePairs";
            const string DictionariesEndPoint = "dictionaries";
            const string DictionariesProperty = "dictionaries";

            var (resourceRequested, property) = resource switch
            {
                CloudResources.LanguagePairs => (LanguagePairsEndPoint, LanguagePairsProperty),
                CloudResources.Dictionaries => (DictionariesEndPoint, DictionariesProperty),
                _ => throw new ArgumentException("Unsupported Resource value")
            };

            var requestUri = $"{accessToken.BaseUri}v4/accounts/{accessToken.AccountId}/{resourceRequested}";
            var response = await Service.SendRequest(HttpMethod.Get, requestUri, accessToken, timeout: Service.ResourceListTimeout);
            var languagePairs = await response.DeserializeResponse<List<T>>(property);
            return languagePairs;
        }

        public static async Task<IReadOnlyList<TranslationResult>> Translate(AccessToken accessToken, PairMapping mappedPair, string[] plainTextSegments)
        {
            var translationResponse = await SendTranslationRequest(accessToken, mappedPair, plainTextSegments);
            await WaitForTranslationCompletion(accessToken, translationResponse.RequestId);
            var content = await GetTranslationInfo<CloudTranslationResponse>(accessToken, translationResponse.RequestId, "content");

            var results = new List<TranslationResult>(content.Translation.Count);
            for (var i = 0; i < content.Translation.Count; i++)
            {
                var translatedXliff = content.Translation[i];
                results.Add(new TranslationResult
                {
                    Translation = translatedXliff,
                    QualityEstimation = SegmentSerializer.ExtractQualityEstimation(translatedXliff)
                });
            }

            return results;
        }

        private static async Task<CloudTranslationRequestResponse> SendTranslationRequest(AccessToken accessToken, PairMapping mappedPair, string[] plainTextSegments)
        {
            var requestUri = $"{accessToken.BaseUri}v4/mt/translations/async";
            var translationRequestModel = CreateTranslationRequest(mappedPair, plainTextSegments);
            var translationRequestModelJson = JsonConvert.SerializeObject(translationRequestModel);
            var content = new StringContent(translationRequestModelJson, Encoding.UTF8, "application/json");
            var response = await Service.SendRequest(HttpMethod.Post, requestUri, accessToken, content);

            if (response.StatusCode == HttpStatusCode.Forbidden
             && IsGroupError(await response.Content.ReadAsStringAsync()))
            {
                throw new HttpRequestException(PluginResources.Translation_GroupNotUsable);
            }

            var translationRequestResponse = await response.DeserializeResponse<CloudTranslationRequestResponse>();
            return translationRequestResponse;
        }

        /// <summary>
        /// Code 1815 rejects a group the user is not in; an empty body answers a user in several groups, none of them
        /// Default Group, when the request names no group.
        /// </summary>
        private static bool IsGroupError(string forbiddenBody) =>
            string.IsNullOrWhiteSpace(forbiddenBody) || Regex.IsMatch(forbiddenBody, @"""code""\s*:\s*1815\b");

        private static CloudTranslationRequest CreateTranslationRequest(PairMapping mappedPair, string[] plainTextSegments)
        {
            var linguisticOptionsDictionary = mappedPair.LinguisticOptions?.ToDictionary(lo => lo.Id, lo => lo.SelectedValue);
            var dictionaries = mappedPair.Dictionaries?.Where(d => d.IsSelected).Select(d => d.DictionaryId).ToArray();

            return new CloudTranslationRequest
            {
                SourceLanguageId = mappedPair.SourceCode,
                TargetLanguageId = mappedPair.TargetCode,
                Input = plainTextSegments,
                InputFormat = "XLIFF",
                Model = mappedPair.SelectedModel.Model,
                Dictionaries = dictionaries,
                LinguisticOptions = linguisticOptionsDictionary,
                QualityEstimation = mappedPair.SelectedModel.QeSupport ? 1 : 0
            };
        }

        private static async Task<CloudTranslationStatus> WaitForTranslationCompletion(AccessToken accessToken, string RequestId)
        {
            CloudTranslationStatus translationStatus;
            bool isWaiting;
            do
            {
                translationStatus = await GetTranslationInfo<CloudTranslationStatus>(accessToken, RequestId);
                isWaiting = translationStatus.Status.Equals("init", StringComparison.OrdinalIgnoreCase)
                         || translationStatus.Status.Equals("translating", StringComparison.OrdinalIgnoreCase);
                if (isWaiting)
                {
                    await Task.Delay(1000);
                }
            } while (isWaiting);

            return translationStatus;
        }

        private static async Task<T> GetTranslationInfo<T>(AccessToken accessToken, string requestId, string endpoint = null)
        {
            var requestUri = $"{accessToken.BaseUri}v4/mt/translations/async/{requestId}/{endpoint}";
            var translationStatusReponse = await Service.SendRequest(HttpMethod.Get, requestUri, accessToken);

            translationStatusReponse.EnsureSuccessStatusCode();

            var translationStatus = await translationStatusReponse.DeserializeResponse<T>();
            return translationStatus;
        }

        public static async Task UpdateFeedback(AccessToken accessToken, string feedbackId, CloudFeedbackItem feedbackRequest)
        {
            var requestUri = $"{accessToken.BaseUri}v4/accounts/{accessToken.AccountId}/feedback/translations/{feedbackId}";
            var payload = JsonConvert.SerializeObject(feedbackRequest);
            using var content = new StringContent(payload, Encoding.UTF8, "application/json");

            var response = await Service.SendRequest(HttpMethod.Put, requestUri, accessToken, content).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
                return;

            var error = await response.DeserializeResponse<LanguageWeaverErrorDetail>("errors", 0);
            throw new Exception($"Code {error.Code}: {error.Description}.");
        }


        public static async Task<string> SendFeedback(AccessToken accessToken, CloudFeedbackItem feedbackRequest)
        {
            var requestUri = $"{accessToken.BaseUri}v4/accounts/{accessToken.AccountId}/feedback/translations";
            var feedbackRequestJson = JsonConvert.SerializeObject(feedbackRequest);
            var content = new StringContent(feedbackRequestJson, new UTF8Encoding(), "application/json");
            var response = await Service.SendRequest(HttpMethod.Post, requestUri, accessToken, content).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
                return JObject.Parse(await response.Content.ReadAsStringAsync())["feedbackId"]?.ToString();

            var error = await response.DeserializeResponse<LanguageWeaverErrorDetail>("errors", 0);
            throw new Exception($"Code {error.Code}: {error.Description}.");
        }

        public static async Task<bool> CreateDictionaryTerm(AccessToken accessToken, PairDictionary pairDictionary, DictionaryTerm newDictionaryTerm)
        {
            var requestUri = $"{accessToken.BaseUri}v4/accounts/{accessToken.AccountId}/dictionaries/{pairDictionary.DictionaryId}/terms";
            var content = JsonConvert.SerializeObject(newDictionaryTerm);
            var stringContent = new StringContent(content, new UTF8Encoding(), "application/json");

            var response = await Service.SendRequest(HttpMethod.Post, requestUri, accessToken, stringContent);
            var isSuccessStatusCode = response.IsSuccessStatusCode;
            if (isSuccessStatusCode) return true;

            var errors = await response.DeserializeResponse<CloudAccountErrors>();
            var error = errors.Errors.FirstOrDefault();
            ErrorHandling.ShowDialog(null, $"Code {error?.Code}", error?.Description);

            return false;
        }

        public static HttpClient GetHttpClient()
        {
            var httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Add(Constants.TraceAppKey, Constants.TraceAppValue);
            httpClient.DefaultRequestHeaders.Add(Constants.TraceAppVersionKey, ApplicationInitializer.CurrentAppVersion);
            return httpClient;
        }

        #region Account subscription - ON HOLD
        public static async Task<CloudAccount> GetAccountDetails(AccessToken accessToken)
        {
            var uri = new Uri($"{accessToken.BaseUri}v4/accounts/{accessToken.AccountId}/subscriptions");
            var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Add("Authorization", $"{accessToken.TokenType} {accessToken.Token}");
            var response = await GetHttpClient().SendAsync(request);
            var responseContent = await response.Content.ReadAsStringAsync();

            var output = JsonConvert.DeserializeObject<CloudAccount>(responseContent);
            return output;
        }

        public static async Task<List<AccountCategoryFeature>> GetSubscriptionDetails(AccessToken accessToken)
        {
            var uri = new Uri($"{accessToken.BaseUri}v4/accounts/{accessToken.AccountId}");
            var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Add("Authorization", $"{accessToken.TokenType} {accessToken.Token}");
            var response = await GetHttpClient().SendAsync(request);
            var responseContent = await response.Content.ReadAsStringAsync();

            var accountCategoryFeatures = JObject.Parse(responseContent)["accountSetting"]["accountCategoryFeatures"].ToObject<List<AccountCategoryFeature>>();
            return accountCategoryFeatures;
        }

        public static async Task<CloudUsageReport> GetUsageReport(AccessToken accessToken, IEnumerable<CloudAccountSubscription> subscriptions)
        {
            var usageReport = new CloudUsageReport();
            foreach (var subscription in subscriptions.Where(sub => sub.IsActive))
            {
                var startDate = DateTime.ParseExact(subscription.StartDate, "yyyy/MM/dd", null);
                var endDate = DateTime.ParseExact(subscription.EndDate, "yyyy/MM/dd", null);

                for (var currentMonthStart = startDate; currentMonthStart < endDate; currentMonthStart = currentMonthStart.AddMonths(3))
                {
                    var currentMonthEnd = currentMonthStart.AddMonths(2);
                    if (currentMonthEnd > endDate)
                    {
                        currentMonthEnd = endDate;
                    }

                    var uri = $"{accessToken.BaseUri}v4/accounts/{accessToken.AccountId}/reports/usage/translations";
                    var request = new HttpRequestMessage(HttpMethod.Get, uri);
                    request.Headers.Add("Authorization", $"{accessToken.TokenType} {accessToken.Token}");

                    var period = new CloudSubscriptionPeriod
                    {
                        StartDate = currentMonthStart.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture),
                        EndDate = currentMonthEnd.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture)
                    };

                    var feedbackRequestJson = JsonConvert.SerializeObject(period);
                    var content = new StringContent(feedbackRequestJson, new UTF8Encoding(), "application/json");

                    var response = await Service.SendRequest(HttpMethod.Post, uri, accessToken, content);
                    var responseContent = await response.Content.ReadAsStringAsync();

                    var currentPeriodUsageReports = JsonConvert.DeserializeObject<CloudUsageReports>(responseContent);

                    foreach (var currentPeriodUsageReport in currentPeriodUsageReports.Reports)
                    {
                        UpdateUsageReport(usageReport, currentPeriodUsageReport);
                    }
                }
            }

            return usageReport;
        }

        private static void UpdateUsageReport(CloudUsageReport totalUsageReport, CloudUsageReport currentPeriodReport)
        {
            totalUsageReport.OutputWordCount += currentPeriodReport.OutputWordCount;
            totalUsageReport.OutputCharCount += currentPeriodReport.OutputCharCount;
            totalUsageReport.Count += currentPeriodReport.Count;
            totalUsageReport.InputWordCount += currentPeriodReport.InputWordCount;
            totalUsageReport.InputCharCount += currentPeriodReport.InputCharCount;
            // Add more properties if needed
        }
        #endregion
    }
}