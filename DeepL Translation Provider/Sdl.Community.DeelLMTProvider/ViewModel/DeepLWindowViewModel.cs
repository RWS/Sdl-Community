using NLog;
using Sdl.Community.DeepLMTProvider.Client;
using Sdl.Community.DeepLMTProvider.Command;
using Sdl.Community.DeepLMTProvider.Interface;
using Sdl.Community.DeepLMTProvider.Model;
using Sdl.Community.DeepLMTProvider.Service;
using Sdl.LanguagePlatform.Core;
using Sdl.LanguagePlatform.TranslationMemoryApi;
using Sdl.TranslationStudioAutomation.IntegrationApi;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Input;

namespace Sdl.Community.DeepLMTProvider.ViewModel
{
    public class DeepLWindowViewModel : ViewModel
    {
        private static readonly Logger Logger = Log.GetLogger(nameof(DeepLWindowViewModel));
        private ObservableCollection<LanguagePairOptions> _languagePairOptions = new();
        private Dictionary<LanguagePair, List<string>> _languagePairValidationErrors = new();

        public DeepLWindowViewModel(DeepLTranslationOptions deepLTranslationOptions, IDeepLGlossaryClient glossaryClient, ITMClient tmClient, IMessageService messageService, ILanguageValidationService languageValidationService)
        {
            IsTellMeAction = true;
            MessageService = messageService;
            GlossaryClient = glossaryClient;
            TMClient = tmClient;
            LanguageValidationService = languageValidationService;

            var currentProject = SdlTradosStudio.Application.GetController<ProjectsController>().CurrentProject;
            Title = $"{Title} - {currentProject.GetProjectInfo().Name}";

            LanguagePairs = deepLTranslationOptions.LanguagePairOptions.Select(lpo => lpo.LanguagePair).ToArray();
            SendPlainText = deepLTranslationOptions.SendPlainText;
            ResendDraft = deepLTranslationOptions.ResendDraft;
            TagType = deepLTranslationOptions.TagHandling;
            TagHandlingVersion = deepLTranslationOptions.TagHandlingVersion;
            SplitSentencesType = deepLTranslationOptions.SplitSentenceHandling;
            PreserveFormatting = deepLTranslationOptions.PreserveFormatting;
            IgnoreTags = deepLTranslationOptions.IgnoreTagsParameter;
            UseLocalCache = deepLTranslationOptions.UseLocalCache;
            SendSurroundingSegments = deepLTranslationOptions.SendSurroundingSegments;
            SendCustomContext = deepLTranslationOptions.SendCustomContext;
            CustomContext = deepLTranslationOptions.CustomContext;

            Options = deepLTranslationOptions;

            LoadCredentialSettings(null);
            LoadLanguagePairSettings();
        }

        public DeepLWindowViewModel(DeepLTranslationOptions deepLTranslationOptions, IDeepLGlossaryClient glossaryClient, ITMClient tmClient, TranslationProviderCredential credentialStore, LanguagePair[] languagePairs, IMessageService messageService, ILanguageValidationService languageValidationService)
        {
            MessageService = messageService;
            LanguagePairs = languagePairs;
            GlossaryClient = glossaryClient;
            TMClient = tmClient;
            LanguageValidationService = languageValidationService;
            IsTellMeAction = false;

            Options = deepLTranslationOptions;

            SendPlainText = deepLTranslationOptions.SendPlainText;
            ResendDraft = deepLTranslationOptions.ResendDraft;
            PreserveFormatting = deepLTranslationOptions.PreserveFormatting;
            TagType = deepLTranslationOptions.TagHandling;
            TagHandlingVersion = deepLTranslationOptions.TagHandlingVersion;
            SplitSentencesType = deepLTranslationOptions.SplitSentenceHandling;
            IgnoreTags = deepLTranslationOptions.IgnoreTagsParameter;
            UseLocalCache = deepLTranslationOptions.UseLocalCache;
            SendSurroundingSegments = deepLTranslationOptions.SendSurroundingSegments;
            SendCustomContext = deepLTranslationOptions.SendCustomContext;
            CustomContext = deepLTranslationOptions.CustomContext;

            PasswordChangedTimer.Elapsed += OnPasswordChanged;

            LoadCredentialSettings(credentialStore);
        }

        public string ApiKey
        {
            get;
            set
            {
                SetField(ref field, value?.Trim());
                PasswordChangedTimer.Enabled = true;
            }
        }

        public bool ApiKeyBoxEnabled { get; set; }

        public string ApiKeyValidationMessage
        {
            get;
            set
            {
                SetField(ref field, value);
                OnPropertyChanged(nameof(OkCommand));
            }
        }

        public ICommand CancelCommand => new ParameterlessCommand(DetachEvents);

        public ICommand ClearCacheCommand => new ParameterlessCommand(ClearCache);

        public bool HasValidationErrors
        {
            get;
            set => SetField(ref field, value);
        }

        public List<string> IgnoreTags
        {
            get;
            set => SetField(ref field, value);
        }

        public bool IsValidating
        {
            get;
            set => SetField(ref field, value);
        }

        public ObservableCollection<LanguagePairOptions> LanguagePairOptions
        {
            get => _languagePairOptions;
            set
            {
                SetField(ref _languagePairOptions, value);

                // Subscribe to changes in language pair options
                if (_languagePairOptions != null)
                {
                    foreach (var option in _languagePairOptions)
                    {
                        option.PropertyChanged += OnLanguagePairOptionChanged;
                    }
                    _languagePairOptions.CollectionChanged += (sender, e) =>
                    {
                        if (e.NewItems != null)
                        {
                            foreach (LanguagePairOptions newOption in e.NewItems)
                            {
                                newOption.PropertyChanged += OnLanguagePairOptionChanged;
                            }
                        }
                        if (e.OldItems != null)
                        {
                            foreach (LanguagePairOptions oldOption in e.OldItems)
                            {
                                oldOption.PropertyChanged -= OnLanguagePairOptionChanged;
                            }
                        }
                    };
                }
            }
        }

        public ICommand OkCommand => new ParameterlessCommand(Save, () => ApiKeyValidationMessage == null);

        public DeepLTranslationOptions Options { get; set; }

        public bool PreserveFormatting
        {
            get;
            set => SetField(ref field, value);
        }

        public bool ResendDraft
        {
            get;
            set => SetField(ref field, value);
        }

        public bool SendSurroundingSegments
        {
            get;
            set => SetField(ref field, value);
        }

        public bool SendCustomContext
        {
            get;
            set => SetField(ref field, value);
        }

        public string CustomContext
        {
            get;
            set => SetField(ref field, value);
        }

        public bool SendPlainText
        {
            get;
            set
            {
                SetField(ref field, value);
                OnPropertyChanged(nameof(IsTagHandlingEnabled));
                OnPropertyChanged(nameof(IsTagHandlingVersionEnabled));
            }
        }

        public SplitSentences SplitSentencesType
        {
            get;
            set => SetField(ref field, value);
        }

        public bool UseLocalCache
        {
            get;
            set => SetField(ref field, value);
        }

        public TagFormat TagType
        {
            get;
            // Add a method here to update the splitsentencestype
            set
            {
                SetField(ref field, value);
                SplitSentencesType = GetDefaultSplitSentences(value);
                OnPropertyChanged(nameof(IsTagHandlingVersionEnabled));
            }
        }

        public TagHandlingVersion TagHandlingVersion
        {
            get;
            set => SetField(ref field, value);
        }

        public bool IsTagHandlingEnabled => TagHandlingControlsEnabled(SendPlainText, TagType).TagHandling;

        public bool IsTagHandlingVersionEnabled => TagHandlingControlsEnabled(SendPlainText, TagType).Version;

        // Plain text is sent without tag handling (EffectiveTagHandling), so neither setting applies to it;
        // the version only applies to XML/HTML tag handling.
        public static (bool TagHandling, bool Version) TagHandlingControlsEnabled(bool sendPlainText, TagFormat tagType) =>
            (!sendPlainText, !sendPlainText && tagType != TagFormat.None);

        public string Title { get; set; } = "DeepL Translation Provider";

        public string ValidationIssues
        {
            get;
            set => SetField(ref field, value);
        }

        public string ValidationMessagePreview
        {
            get;
            set => SetField(ref field, value);
        }

        public string ValidationMessages
        {
            get;
            set => SetField(ref field, value);
        }

        public string ValidationNotes
        {
            get;
            set => SetField(ref field, value);
        }

        private IDeepLGlossaryClient GlossaryClient { get; set; }
        private bool IsTellMeAction { get; }
        private LanguagePair[] LanguagePairs { get; }
        private ILanguageValidationService LanguageValidationService { get; set; }
        private IMessageService MessageService { get; }

        private Timer PasswordChangedTimer { get; } = new()
        {
            Interval = 500,
            AutoReset = false
        };

        private ITMClient TMClient { get; set; }

        public async Task LoadLanguagePairSettings()
        {
            ValidationMessages = null;
            IsValidating = true;
            _languagePairValidationErrors.Clear();

            List<GlossaryInfo> glossaries = [];
            List<DeepLStyle> allStyles = [];
            List<TranslationMemoryInfo> allTMs = [];

            if (DeepLTranslationProviderClient.IsApiKeyValidResponse == null &&
                !string.IsNullOrEmpty(DeepLTranslationProviderClient.ApiKey))
                DeepLTranslationProviderClient.ValidateApiKey();

            if (DeepLTranslationProviderClient.IsApiKeyValidResponse?.IsSuccessStatusCode == true)
            {
                glossaries = await GetGlossaries();
                allStyles = await GetStyles();
                allTMs = await GetTranslationMemories();
            }

            if (ApiKey is null)
            {
                HasValidationErrors = false;
                ValidationIssues = null;
                ValidationNotes = null;
                ValidationMessagePreview = null;
                IsValidating = false;
                return;
            }

            foreach (var languagePair in LanguagePairs)
            {
                var sourceLangCode = languagePair.SourceCulture.RegionNeutralName.ToLowerInvariant();
                var targetLangCode = languagePair.TargetCulture.RegionNeutralName.ToLowerInvariant();

                var languageSavedOptions =
                    Options.LanguagePairOptions?.FirstOrDefault(lpo => lpo.LanguagePair.Equals(languagePair));

                var currentLanguageGlossaries = glossaries?.Where(g =>
                    g.SourceLanguage == sourceLangCode && g.TargetLanguage == targetLangCode ||
                    g.Name == PluginResources.NoGlossary).ToList();

                var selectedGlossary = currentLanguageGlossaries is not null
                    ? GetSelectedGlossaryFromSavedSetting(currentLanguageGlossaries, languageSavedOptions,
                        sourceLangCode,
                        targetLangCode)
                    : GlossaryInfo.NotSupported;

                var currentLanguageStyles = StylesFor(languagePair.TargetCulture, allStyles);

                Logger.Info($"[DeepL] Language pair: {languagePair.SourceCulture} -> {languagePair.TargetCulture}, targetLangCode: '{targetLangCode}'");
                Logger.Info($"[DeepL] All styles count: {allStyles.Count}, filtered styles for this language: {currentLanguageStyles.Count}");
                foreach (var style in currentLanguageStyles) Logger.Info($"[DeepL]   - Style: '{style.Name}', Language: '{style.Language}'");

                var selectedStyle = currentLanguageStyles.FirstOrDefault(s => s.ID == languageSavedOptions?.SelectedStyle?.ID);
                var formality = languageSavedOptions?.Formality ?? Formality.Default;
                var modelType = languageSavedOptions?.ModelType ?? ModelType.Prefer_Quality_Optimized;

                var currentLanguageTMs = allTMs
                    .Where(tm =>
                        tm.SourceLanguage == sourceLangCode &&
                        tm.TargetLanguages?.Any(t => t == targetLangCode || t.StartsWith(targetLangCode + "-")) == true)
                    .ToList();
                currentLanguageTMs.Insert(0, TranslationMemoryInfo.NoTranslationMemory);

                var selectedTM = currentLanguageTMs.FirstOrDefault(tm => tm.Id == languageSavedOptions?.SelectedTranslationMemory?.Id)
                    ?? currentLanguageTMs.First(tm => tm.Name == PluginResources.NoTranslationMemory);

                var newLanguagePairOptions = new LanguagePairOptions
                {
                    Formality = formality,
                    Glossaries = currentLanguageGlossaries,
                    SelectedGlossary = selectedGlossary,
                    LanguagePair = languagePair,
                    SelectedStyle = selectedStyle,
                    Styles = currentLanguageStyles,
                    ModelType = modelType,
                    TranslationMemories = currentLanguageTMs,
                    SelectedTranslationMemory = selectedTM,
                };

                // Validate language pair settings using V3 API
                var lpValid = await ValidateLanguagePairSettings(newLanguagePairOptions);

                var oldLanguagePairOption = LanguagePairOptions.FirstOrDefault(lpo => lpo.LanguagePair.Equals(languagePair));

                LanguagePairOptions.Remove(oldLanguagePairOption);
                if (lpValid) LanguagePairOptions.Add(newLanguagePairOptions);
            }

            // Update overall validation message
            UpdateValidationMessages();
            IsValidating = false;
        }

        public static List<DeepLStyle> StylesFor(Sdl.Core.Globalization.CultureCode target, List<DeepLStyle> styles)
        {
            var (deepLCode, _, _) = Service.LanguageValidationService.GetDeepLLanguageCode(target, false);
            string[] applicableLanguages = [target.Name, deepLCode, deepLCode.Split('-')[0]];

            return styles.Where(style =>
                    applicableLanguages.Contains(style.Language, StringComparer.OrdinalIgnoreCase) || style.Name == PluginResources.NoStyle)
                .ToList();
        }

        private static GlossaryInfo GetSelectedGlossaryFromSavedSetting(List<GlossaryInfo> glossaries, LanguagePairOptions languageSavedOptions, string sourceLangCode, string targetLangCode)
        {
            var glossaryId = languageSavedOptions == null
                ? GlobalSettings.GetLastUsedGlossaryId((sourceLangCode, targetLangCode))
                : languageSavedOptions.SelectedGlossary?.Id;

            return string.IsNullOrWhiteSpace(glossaryId)
                ? glossaries.FirstOrDefault(g => g.Name == PluginResources.NoGlossary)
                : glossaries.FirstOrDefault(g => g.Id == glossaryId);
        }

        private void ClearCache()
        {
            if (!MessageService.ShowDialog(
                    "Delete all locally cached DeepL translations? They will be requested from DeepL again on the next lookup.",
                    "Clear cache"))
                return;

            DeepLTranslationCache.Instance.Clear();
        }

        private void AskUserToRestart()
        {
            var editorController = SdlTradosStudio.Application.GetController<EditorController>();
            var documentsOpened = editorController.GetDocuments().Any();

            if (documentsOpened)
            {
                MessageService.ShowWarning(PluginResources.SettingsUpdated_ReopenFilesForEditing,
                    PluginResources.SettingsUpdated);
            }
        }

        private void DetachEvents()
        {
            PasswordChangedTimer.Elapsed -= OnPasswordChanged;

            // Unsubscribe from language pair options changes
            if (_languagePairOptions == null) return;

            foreach (var option in _languagePairOptions) option.PropertyChanged -= OnLanguagePairOptionChanged;
        }

        private void Dispatcher_LoadLanguagePairSettings() =>
                    Application.Current.Dispatcher.Invoke(LoadLanguagePairSettings);

        private SplitSentences GetDefaultSplitSentences(TagFormat tagFormat)
        => tagFormat == TagFormat.None
            ? SplitSentences.Default
            : SplitSentences.NoNewlines;

        private async Task<List<GlossaryInfo>> GetGlossaries()
        {
            var (success, glossaries, message) =
                await GlossaryClient.GetGlossaries(DeepLTranslationProviderClient.ApiKey);
            if (!success)
            {
                HandleError(message);
                glossaries = [];
            }

            glossaries?.Add(GlossaryInfo.NoGlossary);
            return glossaries;
        }

        private async Task<List<DeepLStyle>> GetStyles()
        {
            var styles = await StyleClient.GetStyles(ApiKey).ConfigureAwait(false) ?? [];
            styles.Add(DeepLStyle.NoStyle);
            return styles;
        }

        private async Task<List<TranslationMemoryInfo>> GetTranslationMemories()
        {
            var (success, tms, message) = await TMClient.GetTranslationMemoriesAsync(DeepLTranslationProviderClient.ApiKey);
            if (!success)
            {
                HandleError(message);
                tms = [];
            }
            return tms ?? [];
        }

        private void HandleError(string message, [CallerMemberName] string failingMethod = null)
        {
            ValidationMessages = message;
        }

        private void LoadCredentialSettings(TranslationProviderCredential credentialStore)
        {
            if (IsTellMeAction)
            {
                ApiKeyBoxEnabled = false;
            }
            else
            {
                ApiKeyBoxEnabled = true;
                ApiKey = credentialStore?.Credential;
                Options.ApiKey = ApiKey;
            }
        }

        private async void OnLanguagePairOptionChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (sender is LanguagePairOptions option && !string.IsNullOrEmpty(ApiKey))
            {
                // Only validate specific properties that affect compatibility
                if (e.PropertyName == "Formality" ||
                    e.PropertyName == "ModelType" ||
                    e.PropertyName == "SelectedGlossary")
                {
                    await ValidateLanguagePairSettings(option);
                    UpdateValidationMessages();
                }
            }
        }

        private void OnPasswordChanged(object sender, EventArgs e)
        {
            DeepLTranslationProviderClient.ApiKey = ApiKey;
            DeepLTranslationProviderClient.ValidateApiKey();
            SetApiKeyValidityLabel();
            Dispatcher_LoadLanguagePairSettings();
        }

        private void Save()
        {
            DeepLTranslationProviderClient.ApiKey = ApiKey;
            DeepLTranslationProviderClient.ValidateApiKey();
            SetApiKeyValidityLabel();

            Options.SendPlainText = SendPlainText;
            Options.ResendDraft = ResendDraft;
            Options.ApiKey = ApiKey;
            Options.LanguagePairOptions = [.. LanguagePairOptions];
            Options.PreserveFormatting = PreserveFormatting;
            Options.TagHandling = TagType;
            Options.TagHandlingVersion = TagHandlingVersion;
            Options.SplitSentenceHandling = SplitSentencesType;
            Options.IgnoreTagsParameter = IgnoreTags;
            Options.UseLocalCache = UseLocalCache;
            Options.SendSurroundingSegments = SendSurroundingSegments;
            Options.SendCustomContext = SendCustomContext;
            Options.CustomContext = CustomContext;

            var glossaryIds = Options.LanguagePairOptions.ToDictionary(
                lpo => (lpo.LanguagePair.SourceCulture.Name, lpo.LanguagePair.TargetCulture.Name),
                lpo => lpo.SelectedGlossary?.Id);
            GlobalSettings.SetLastUsedGlossaryIds(glossaryIds);

            DetachEvents();

            if (IsTellMeAction)
            {
                AskUserToRestart();
            }
        }

        private void SetApiKeyValidityLabel()
        {
            if (!string.IsNullOrEmpty(ApiKey))
            {
                ApiKeyValidationMessage = null;

                var isApiKeyValidResponse = DeepLTranslationProviderClient.IsApiKeyValidResponse;
                if (isApiKeyValidResponse?.IsSuccessStatusCode ?? false)
                    return;

                if (isApiKeyValidResponse == null)
                {
                    SetValidationBlockMessage("DeepL could not be reached. Check your internet connection and try again.");
                    return;
                }

                SetValidationBlockMessage(isApiKeyValidResponse.StatusCode == HttpStatusCode.Forbidden
                    ? "Authorization failed. Please supply a valid API Key."
                    : $"{isApiKeyValidResponse.StatusCode}");

                return;
            }

            SetValidationBlockMessage(PluginResources.ApiKeyIsRequired_ValidationBlockMessage);
        }

        private void SetValidationBlockMessage(string message = null)
        {
            ApiKeyValidationMessage = message;
        }

        private void UpdateValidationMessages()
        {
            if (!_languagePairValidationErrors.Any())
            {
                HasValidationErrors = false;
                ValidationIssues = null;
                ValidationNotes = null;
                ValidationMessages = null;
                ValidationMessagePreview = null;
                return;
            }

            var issuesBuilder = new StringBuilder();
            var notesBuilder = new StringBuilder();

            foreach (var kvp in _languagePairValidationErrors)
            {
                var languagePair = kvp.Key;
                var messages = kvp.Value;

                var infoMessages = messages.Where(msg => msg.StartsWith("ℹ️")).ToList();
                var errorMessages = messages.Where(msg => !msg.StartsWith("ℹ️")).ToList();

                if (errorMessages.Any())
                {
                    issuesBuilder.AppendLine($"• {languagePair.SourceCulture} → {languagePair.TargetCulture}:");
                    foreach (var error in errorMessages)
                        issuesBuilder.AppendLine($"  - {error}");
                    issuesBuilder.AppendLine();
                }

                if (infoMessages.Any())
                {
                    notesBuilder.AppendLine($"• {languagePair.SourceCulture} → {languagePair.TargetCulture}:");
                    foreach (var info in infoMessages)
                        notesBuilder.AppendLine($"  {info}");
                    notesBuilder.AppendLine();
                }
            }

            HasValidationErrors = issuesBuilder.Length > 0;
            ValidationIssues = issuesBuilder.Length > 0 ? issuesBuilder.ToString().Trim() : null;
            ValidationNotes = notesBuilder.Length > 0 ? notesBuilder.ToString().Trim() : null;
            ValidationMessages = ValidationIssues ?? ValidationNotes;

            var errorPairCount = _languagePairValidationErrors.Values.Count(msgs => msgs.Any(m => !m.StartsWith("\u2139\ufe0f")));
            var infoPairCount = _languagePairValidationErrors.Values.Count(msgs => msgs.Any(m => m.StartsWith("\u2139\ufe0f")));

            var previewParts = new List<string>();
            if (errorPairCount > 0)
                previewParts.Add($"\u26a0\ufe0f {errorPairCount} pair{(errorPairCount > 1 ? "s" : "")} with issues");
            if (infoPairCount > 0)
                previewParts.Add($"\u2139\ufe0f {infoPairCount} pair{(infoPairCount > 1 ? "s" : "")} with notes");

            ValidationMessagePreview = string.Join(", ", previewParts) + " \u2014 click to view";
        }

        private async Task<bool> ValidateLanguagePairSettings(LanguagePairOptions options)
        {
            if (string.IsNullOrEmpty(ApiKey) || options?.LanguagePair == null) return false;

            var languagePair = options.LanguagePair;

            try
            {
                var result = await LanguageValidationService.ValidateAsync(languagePair, ApiKey);

                options.Apply(result);

                var allMessages = result.Messages.ToList();
                if (allMessages.Any())
                    _languagePairValidationErrors[languagePair] = allMessages;
                else
                    _languagePairValidationErrors.Remove(languagePair);

                return result.IsSourceLanguageSupported && result.IsTargetLanguageSupported;
            }
            catch (Exception ex)
            {
                options.ResetToUnsupported();
                _languagePairValidationErrors[languagePair] = [$"Unable to validate language pair settings: {ex.Message}"];
                return false;
            }
        }
    }
}