using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using GoogleCloudTranslationProvider.Extensions;
using GoogleCloudTranslationProvider.Helpers;
using GoogleCloudTranslationProvider.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NLog;
using Sdl.Core.Globalization;
using Sdl.LanguagePlatform.Core;
using LogManager = NLog.LogManager;

namespace GoogleCloudTranslationProvider.GoogleAPI
{
	public class V2Connector
	{
		private readonly Logger _logger = LogManager.GetCurrentClassLogger();
		private readonly HtmlUtil _htmlUtil;

		private string _apiKey;
		private HashSet<string> _supportedLanguageCodes;
		private Exception _supportedLanguagesError;

		public V2Connector(string apiKey, HtmlUtil htmlUtil)
		{
			ApiKey = apiKey;
			_htmlUtil = htmlUtil;
		}

		public string ApiKey
		{
			get => _apiKey;
			set
			{
				if (_apiKey == value)
				{
					return;
				}

				_apiKey = value;
				_supportedLanguageCodes = null;
				_supportedLanguagesError = null;
			}
		}

		public async Task<List<V2LanguageModel>> GetLanguages()
		{
			var url = $"{Constants.TranslationUri}/languages?key={ApiKey}&target=en";
			var httpClient = new HttpClient();
			var response = httpClient.GetAsync(url).Result;

			if (response.IsSuccessStatusCode)
			{
				var jsonResponse = await response.Content.ReadAsStringAsync();
				var result = JsonConvert.DeserializeObject<dynamic>(jsonResponse);

				var languages = result.data.languages;

				var output = new List<V2LanguageModel>();
				foreach (var language in languages)
				{
					output.Add(new()
					{
						LanguageCode = language.language,
						LanguageName = language.name,
					});
				}

				return output;
			}
			else
			{
				var errorBody = await response.Content.ReadAsStringAsync();
				var googleError = ExtractGoogleErrorMessage(errorBody);
				throw new Exception(string.IsNullOrEmpty(googleError)
					? $"Failed to retrieve the list of languages ({(int)response.StatusCode} {response.ReasonPhrase})."
					: $"Failed to retrieve the list of languages: {googleError}");
			}
		}

		public bool CredentialsAreValid()
		{
			try
			{
				DownloadRequest(Constants.TranslationUri, "de", "test");
				return true;
			}
			catch (Exception ex)
			{
				_logger.Error($"{MethodBase.GetCurrentMethod().Name} {ex.Message}\n {ex.StackTrace}");
				ErrorHandler.HandleError(ex);
				return false;
			}
		}

		public string Translate(LanguagePair languagePair, string text, string format = null)
		{
			text = format is null ? HttpUtility.HtmlEncode(text) : text;
			format ??= "html";
			return DoTranslate(languagePair, text, format);
		}

		public bool IsSupportedLanguagePair(CultureCode sourceCulture, CultureCode targetCulture)
		{
			var sourceLanguage = sourceCulture.GetLanguageCode(ApiVersion.V2);
			var targetLanguage = targetCulture.GetLanguageCode(ApiVersion.V2);

			if (string.IsNullOrEmpty(sourceLanguage) || string.IsNullOrEmpty(targetLanguage))
			{
				return false;
			}

			return IsSupportedLanguagePair(GetSupportedLanguageCodes(), sourceLanguage, targetLanguage);
		}

		// V2 Basic has no per-pair restrictions: a pair is supported when Google lists both codes.
		internal static bool IsSupportedLanguagePair(ISet<string> supportedLanguageCodes, string sourceLanguage, string targetLanguage)
		{
			return supportedLanguageCodes is not null
				&& !string.IsNullOrEmpty(sourceLanguage)
				&& !string.IsNullOrEmpty(targetLanguage)
				&& supportedLanguageCodes.Contains(sourceLanguage)
				&& supportedLanguageCodes.Contains(targetLanguage);
		}

		internal static HashSet<string> ParseLanguageCodes(string languagesResponse)
		{
			var languages = JObject.Parse(languagesResponse)["data"]?["languages"] ?? new JArray();
			return new HashSet<string>(
				languages.Select(language => language["language"]?.ToString()).Where(code => !string.IsNullOrEmpty(code)),
				StringComparer.OrdinalIgnoreCase);
		}

		// Returns Google's error.message plus any fieldViolations, or null if the body is not a Google error.
		internal static string ExtractGoogleErrorMessage(string errorBody)
		{
			if (string.IsNullOrWhiteSpace(errorBody))
			{
				return null;
			}

			try
			{
				var error = JObject.Parse(errorBody)["error"];
				var message = error?["message"]?.ToString();
				if (string.IsNullOrEmpty(message))
				{
					return null;
				}

				var violations = (error["details"] as JArray ?? new JArray())
					.SelectMany(detail => detail["fieldViolations"] as JArray ?? new JArray())
					.Select(violation => $"{violation["field"]}: {violation["description"]}")
					.ToList();

				return violations.Any()
					? $"{message} ({string.Join("; ", violations)})"
					: message;
			}
			catch (JsonException)
			{
				return null;
			}
		}

		private HashSet<string> GetSupportedLanguageCodes()
		{
			if (_supportedLanguageCodes is not null)
			{
				return _supportedLanguageCodes;
			}

			// Report a failed lookup once per key, not once per language pair.
			if (_supportedLanguagesError is not null)
			{
				throw _supportedLanguagesError;
			}

			try
			{
				if (string.IsNullOrEmpty(ApiKey))
				{
					throw new Exception(PluginResources.ApiConnectionGoogleNoKeyErrorMessage);
				}

				// No "target" parameter: on /languages it only sets the display language of the names,
				// and Google rejects regional codes such as fr-CA there.
				var response = SendGetRequest($"{Constants.LanguagesUri}?key={ApiKey}");
				_supportedLanguageCodes = ParseLanguageCodes(response);
				return _supportedLanguageCodes;
			}
			catch (Exception e)
			{
				_logger.Error($"{MethodBase.GetCurrentMethod().Name} {e.Message}\n {e.StackTrace}");
				var message = PluginResources.LangPairAuthErrorMsg1 + Environment.NewLine
					+ PluginResources.LangPairAuthErrorMsg2 + Environment.NewLine + Environment.NewLine
					+ e.Message;
				_supportedLanguagesError = new Exception(message, e);
				ErrorHandler.HandleError(message, Constants.GoogleNaming_ShortName);
				throw _supportedLanguagesError;
			}
		}

		private string DoTranslate(LanguagePair languagePair, string text, string format)
		{
			try
			{
				return TryDoTranslate(languagePair, text, format);
			}
			catch (Exception e)
			{
				_logger.Error($"{MethodBase.GetCurrentMethod().Name} {e.Message}\n {e.StackTrace}");
				if (text.Length >= 5000)
				{
					throw new Exception(string.Format(PluginResources.V2Api_CharacterLimit, text.Length));
				}

				throw new Exception(e.Message);
			}
		}

		private string TryDoTranslate(LanguagePair languagePair, string text, string format)
		{
			if (string.IsNullOrEmpty(ApiKey))
			{
				throw new Exception(PluginResources.ApiConnectionGoogleNoKeyErrorMessage);
			}

			var targetCode = languagePair.TargetCulture.GetLanguageCode(ApiVersion.V2);
			var result = DownloadRequest(Constants.TranslationUri, targetCode, text, format);
			var returnedResult = GetTranslation(result);
			var decodedResult = _htmlUtil.HtmlDecode(returnedResult).RemoveZeroWidthSpaces();
			return decodedResult;
		}

		private string DownloadRequest(string uri, string targetLanguage, string text = null, string format = null)
		{
			var url = string.Format(
				"{0}?key={1}{2}&target={3}{4}",
				uri,
				ApiKey,
				text is not null ? $"&q={text.EncodeSpecialChars()}" : string.Empty,
				targetLanguage,
				format is not null ? $"&format={format}" : string.Empty);

			return SendGetRequest(url);
		}

		// WebClient hides Google's error body behind "(400) Bad Request"; surface it instead.
		// The URL is never included in the exception because it carries the API key.
		private static string SendGetRequest(string url)
		{
			using var webClient = new WebClient { Encoding = Encoding.UTF8 };
			try
			{
				return webClient.DownloadString(url);
			}
			catch (WebException e) when (e.Response is HttpWebResponse response)
			{
				string errorBody;
				using (response)
				using (var reader = new System.IO.StreamReader(response.GetResponseStream() ?? System.IO.Stream.Null, Encoding.UTF8))
				{
					errorBody = reader.ReadToEnd();
				}

				var googleError = ExtractGoogleErrorMessage(errorBody);
				if (string.IsNullOrEmpty(googleError))
				{
					throw;
				}

				throw new WebException($"{e.Message} {googleError}", e, e.Status, null);
			}
		}

		private string GetTranslation(string input)
		{
			var jsonObject = JObject.Parse(input)["data"]["translations"];
			return jsonObject[0]["translatedText"].ToString();
		}
	}
}