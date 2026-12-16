using LanguageMappingProvider;
using LanguageWeaverProvider.Command;
using LanguageWeaverProvider.Extensions;
using LanguageWeaverProvider.Helpers;
using LanguageWeaverProvider.LanguageMappingProvider;
using LanguageWeaverProvider.LanguageMappingProvider.View;
using LanguageWeaverProvider.LanguageMappingProvider.ViewModel;
using LanguageWeaverProvider.Model;
using LanguageWeaverProvider.Model.Interface;
using LanguageWeaverProvider.Services;
using LanguageWeaverProvider.View;
using NLog;
using Sdl.LanguagePlatform.Core;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Input;

namespace LanguageWeaverProvider.ViewModel
{
    public class PairMappingViewModel : BaseViewModel
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        private readonly ILanguageMappingDatabase _languageMappingDatabase;
        private readonly LanguagePair[] _languagePairs;
        private readonly ITranslationOptions _translationOptions;

        private string _groupId;
        private IReadOnlyList<CloudGroup> _groups = [];
        private string _loadingAction;
        private ObservableCollection<PairMapping> _pairMappings;
        private CloudGroup _selectedGroup;
        private PairMapping _selectedPairMapping;
        private SettingsViewModel _settingsViewModel;
        private bool _showSettingsView;
        private string _windowTitle;

        public PairMappingViewModel(ITranslationOptions translationOptions, LanguagePair[] languagePairs)
        {
            LoadingAction = "Loading views...";
            WindowTitle = Constants.PairMapping_MainWindow;
            _languagePairs = languagePairs;
            _translationOptions = translationOptions;
            _languageMappingDatabase = DatabaseControl.InitializeDatabase();
            InitializeSettingsView();
            InitializeCommands();
            LoadPairMapping();
        }

        public delegate void CloseWindowEventRaiser();

        public event CloseWindowEventRaiser CloseEventRaised;

        public ICommand CloseCommand { get; private set; }

        public IReadOnlyList<CloudGroup> Groups
        {
            get => _groups;
            private set
            {
                _groups = value;
                OnPropertyChanged();
            }
        }

        public string LoadingAction
        {
            get => _loadingAction;
            set
            {
                _loadingAction = value;
                OnPropertyChanged();
            }
        }

        public ICommand NavigateToCommand { get; private set; }

        public ICommand OpenLanguageMappingProviderViewCommand { get; private set; }

        public ICommand OpenSettingsViewCommand { get; private set; }

        public ObservableCollection<PairMapping> PairMappings
        {
            get => _pairMappings;
            set
            {
                if (_pairMappings == value) return;
                _pairMappings = value;
                OnPropertyChanged();
            }
        }

        public ICommand ResetAndIdentifyPairsCommand { get; private set; }

        public bool SaveChanges { get; private set; }

        public ICommand SaveCommand { get; private set; }

        public ICommand SignInAgainCommand { get; private set; }

        public CloudGroup SelectedGroup
        {
            get => _selectedGroup;
            set
            {
                if (value is null || value == _selectedGroup) return;
                SwitchGroup(value);
            }
        }

        public PairMapping SelectedPairMapping
        {
            get => _selectedPairMapping;
            set
            {
                _selectedPairMapping = value;
                OnPropertyChanged();
            }
        }

        public SettingsViewModel SettingsView
        {
            get => _settingsViewModel;
            set
            {
                _settingsViewModel = value;
                OnPropertyChanged();
            }
        }

        public bool ShowSettingsView
        {
            get => _showSettingsView;
            set
            {
                _showSettingsView = value;
                OnPropertyChanged();
            }
        }

        public string WindowTitle
        {
            get => _windowTitle;
            set
            {
                _windowTitle = value;
                OnPropertyChanged();
            }
        }

        private void Close(object parameter)
        {
            SaveChanges = false;
            CloseEventRaised.Invoke();
        }

        private bool ContinueWithDisabledLinguisticOptions()
        {
            var result = ThemedMessageBox.Show("In order to use Quality Estimation, it needs to be enabled. Do you want to proceed? ", "Confirmation", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
            return result == System.Windows.MessageBoxResult.Yes;
        }

        private async Task<bool> CreatePairMappings()
        {
            var originalPairMappings = PairMappings;
            PairMappings = [];
            var mappedLanguages = _languageMappingDatabase.GetMappedLanguages();
            IEnumerable<PairModel> accountModels;
            IEnumerable<PairDictionary> accountDictionaries;
            var accessToken = _translationOptions.AccessToken?.WithGroup(_groupId);
            try
            {
                LoadingAction = "Getting models...";
                accountModels = _translationOptions.PluginVersion switch
                {
                    PluginVersion.LanguageWeaverCloud => await CloudService.GetResources<PairModel>(accessToken, CloudResources.LanguagePairs),
                    PluginVersion.LanguageWeaverEdge => await EdgeService.GetLanguagePairs(accessToken),
                    _ => throw new ArgumentException("Unsupport PluginVersion value")
                };

                LoadingAction = "Getting dictionaries...";
                accountDictionaries = _translationOptions.PluginVersion switch
                {
                    PluginVersion.LanguageWeaverCloud => await CloudService.GetResources<PairDictionary>(accessToken, CloudResources.Dictionaries),
                    PluginVersion.LanguageWeaverEdge => await EdgeService.GetDictionaries(accessToken),
                    _ => throw new ArgumentException("Unsupport PluginVersion value")
                };
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Could not load the account's models and dictionaries.");
                PairMappings = originalPairMappings;
                LoadingAction = null;
                var message = ex is TaskCanceledException
                    ? "Language Weaver did not send your account's models in time. Check your network connection and try again."
                    : ex.Message;
                ex.ShowDialog("Getting models", message, true);
                return false;
            }

            if (accountModels is null)
            {
                PairMappings = originalPairMappings;
                LoadingAction = null;
                return false;
            }

            accountDictionaries ??= [];
            LoadingAction = "Loading resources...";
            foreach (var languagePair in _languagePairs)
            {
                var mappedLanguagePairs = mappedLanguages.Where(mappedLang => mappedLang.TradosCode.Equals(languagePair.SourceCultureName) || mappedLang.TradosCode.Equals(languagePair.TargetCultureName));
                var mappedSource = mappedLanguagePairs.FirstOrDefault(mappedLang => mappedLang.TradosCode.Equals(languagePair.SourceCultureName));
                var mappedTarget = mappedLanguagePairs.FirstOrDefault(mappedLang => mappedLang.TradosCode.Equals(languagePair.TargetCultureName));
                var displayName = $"{mappedSource.Name} ({mappedSource.Region}) - {mappedTarget?.Name} ({mappedTarget?.Region})";

                var models = GetModels(accountModels, mappedSource.LanguageCode, mappedTarget.LanguageCode, languagePair.SourceCultureName, languagePair.TargetCultureName);
                if (!models.Any())
                {
                    models.Add(new PairModel()
                    {
                        Name = PluginResources.PairModel_Model_Unavailable,
                        DisplayName = PluginResources.PairModel_Model_Unavailable,
                        SourceLanguageId = mappedSource.LanguageCode,
                        TargetLanguageId = mappedTarget.LanguageCode
                    });
                }

                var sourceCode = models[0].SourceLanguageId;
                var targetCode = models[0].TargetLanguageId;
                var currentModel = originalPairMappings?.FirstOrDefault(pair => pair.DisplayName.Equals(displayName));
                if (currentModel is not null
                 && sourceCode.Equals(currentModel.SourceCode)
                 && targetCode.Equals(currentModel.TargetCode))
                {
                    PairMappings.Add(currentModel);
                    continue;
                }

                var dictionaries = accountDictionaries.Where(dictionary => dictionary.Source.Equals(sourceCode) && dictionary.Target.Equals(targetCode))
                                                      .OrderBy(dictionary => dictionary.Name)
                                                      .Select(dictionary => dictionary.Clone())
                                                      .ToList();
                dictionaries.ForEach(x => x.LanguagePair = languagePair);

                PairMappings.Add(new PairMapping
                {
                    DisplayName = displayName,
                    SourceCode = sourceCode,
                    TargetCode = targetCode,
                    LanguagePair = languagePair,
                    Models = models,
                    SelectedModel = SelectDefault(_translationOptions.PluginVersion, models),
                    Dictionaries = dictionaries
                });
            }

            LoadingAction = null;
            return true;
        }

        public static List<PairModel> GetModels(IEnumerable<PairModel> accountModels, string sourceCode, string targetCode, string sourceCultureName, string targetCultureName)
        {
            return (from source in GetCodeCandidates(sourceCode, sourceCultureName).Distinct()
                    from target in GetCodeCandidates(targetCode, targetCultureName).Distinct()
                    select accountModels.Where(model => model.SourceLanguageId == source && model.TargetLanguageId == target)
                                        .Select(model => model.Clone())
                                        .ToList())
                   .FirstOrDefault(models => models.Any()) ?? [];
        }

        private static IEnumerable<string> GetCodeCandidates(string languageCode, string cultureName)
        {
            yield return languageCode;
            CultureInfo culture;
            try { culture = CultureInfo.GetCultureInfo(cultureName).Parent; }
            catch (CultureNotFoundException) { yield break; }

            var languageCodes = DatabaseControl.GetLanguageCodes();
            for (; culture.Name != string.Empty; culture = culture.Parent)
            {
                if (languageCodes.FirstOrDefault(language => language.TradosCode == culture.Name)?.LanguageCode is string parentCode)
                    yield return parentCode;
            }
        }

        public static PairModel SelectDefault(PluginVersion pluginVersion, IReadOnlyList<PairModel> models)
        {
            return models.FirstOrDefault(model => model.DisplayName?.Trim().Equals("Pro") == true) ??
                   models.FirstOrDefault(model => model.Model?.ToLower().Contains("pro") == true) ??
                   models.FirstOrDefault();
        }

        public static CloudGroup SelectInitialGroup(IReadOnlyList<CloudGroup> groups, string savedGroupId)
        {
            if (groups.Count < 2)
            {
                return null;
            }

            return groups.FirstOrDefault(group => group.Id == savedGroupId) ??
                   groups.FirstOrDefault(group => group.Name == Constants.CloudDefaultGroupName) ??
                   groups.OrderBy(group => group.Name, StringComparer.CurrentCultureIgnoreCase).First();
        }

        public static bool SavedMappingsAreFromAnotherGroup(IReadOnlyList<CloudGroup> groups, string savedGroupId)
        {
            return savedGroupId is null
                ? groups.Count > 1 && SelectInitialGroup(groups, null).Name != Constants.CloudDefaultGroupName
                : groups.All(group => group.Id != savedGroupId);
        }

        private void InitializeCommands()
        {
            SaveCommand = new RelayCommand(Save);
            CloseCommand = new RelayCommand(Close);
            NavigateToCommand = new RelayCommand(NavigateTo);
            OpenSettingsViewCommand = new RelayCommand(OpenSettingsView);
            ResetAndIdentifyPairsCommand = new RelayCommand(ResetAndIdentifyPairs);
            OpenLanguageMappingProviderViewCommand = new RelayCommand(OpenLanguageMappingProviderView);
            SignInAgainCommand = new RelayCommand(SignInAgain);
        }

        private void InitializeSettingsView()
        {
            var settingsViewModel = new SettingsViewModel(_translationOptions);
            _settingsViewModel = settingsViewModel;
        }

        private async void LanguageMappingUpdated(object sender, EventArgs e)
        {
            await CreatePairMappings();
        }

        private bool LinguisticOptionsAreActive()
        {
            foreach (var pairMapping in PairMappings)
            {
                var linguisticOptions = pairMapping.LinguisticOptions?.Where(x => x.Name.Equals("qualityestimation", StringComparison.InvariantCultureIgnoreCase));
                if (linguisticOptions is null)
                {
                    continue;
                }

                foreach (var linguisticOption in linguisticOptions)
                {
                    var isQeActive = linguisticOption.SelectedValue.Equals("enabled", StringComparison.InvariantCultureIgnoreCase)
                                  || linguisticOption.SelectedValue.Equals("active", StringComparison.InvariantCultureIgnoreCase);
                    if (!isQeActive)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <returns>The user's groups, or <c>null</c> when they could not be read; the saved group then stays in use.</returns>
        private async Task<List<CloudGroup>> LoadGroups()
        {
            _groupId = _translationOptions.GroupId;
            if (_translationOptions.PluginVersion != PluginVersion.LanguageWeaverCloud || _translationOptions.AccessToken is null)
            {
                return null;
            }

            LoadingAction = "Getting groups...";
            try
            {
                await Service.ValidateTokenAsync(_translationOptions, false);
                var groups = await CloudService.GetGroups(_translationOptions.AccessToken, _translationOptions.AuthenticationType);
                _selectedGroup = SelectInitialGroup(groups, _translationOptions.GroupId);
                _groupId = _selectedGroup?.Id;
                Groups = groups.Count > 1 ? groups : [];
                OnPropertyChanged(nameof(SelectedGroup));
                return groups;
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Could not load the user's groups.");
                return null;
            }
        }

        private async void LoadPairMapping()
        {
            var groups = await LoadGroups();
            if (_translationOptions.PairMappings is null || !_translationOptions.PairMappings.Any())
            {
                await CreatePairMappings();
                return;
            }

            if (groups is not null
             && SavedMappingsAreFromAnotherGroup(groups, _translationOptions.GroupId)
             && await CreatePairMappings())
            {
                return;
            }

            LoadingAction = "Loading resources...";
            await Task.Delay(0);
            await CloudModelFlagsRefresher.RefreshAsync(_translationOptions, force: true);
            var pairMappings = new ObservableCollection<PairMapping>();
            foreach (var pairMapping in _translationOptions.PairMappings)
            {
                var selectedModelName = pairMapping.SelectedModel.Name;
                var selectedModel = pairMapping.Models.FirstOrDefault(x => x.Name == selectedModelName);
                var newPairMapping = new PairMapping()
                {
                    DisplayName = pairMapping.DisplayName,
                    SourceCode = pairMapping.SourceCode,
                    TargetCode = pairMapping.TargetCode,
                    LanguagePair = pairMapping.LanguagePair,
                    Models = pairMapping.Models,
                    SelectedModel = selectedModel,
                    Dictionaries = pairMapping.Dictionaries
                };

                pairMappings.Add(newPairMapping);
            }

            PairMappings = pairMappings;
            LoadingAction = null;
        }

        private void NavigateTo(object parameter)
        {
            if (parameter is not string uriTarget)
            {
                return;
            }

            Process.Start(uriTarget);
        }

        private void OpenLanguageMappingProviderView(object parameter)
        {
            var lmpViewModel = new LanguageMappingProviderViewModel(_languageMappingDatabase, _translationOptions.PluginVersion);
            lmpViewModel.LanguageMappingUpdated += LanguageMappingUpdated;

            var lmpView = new LanguageMappingProviderView() { DataContext = lmpViewModel };
            lmpViewModel.CloseEventRaised += lmpView.Close;

            lmpView.ShowDialog();
        }

        private void OpenSettingsView(object parameter)
        {
            var settingsView = new SettingsWindow() { DataContext = _settingsViewModel };
            settingsView.ShowDialog();
        }

        private async void ResetAndIdentifyPairs(object parameter)
        {
            if (parameter is string parameterString
             && parameterString.Equals(PluginResources.PairMappingView_Buttons_Reset))
            {
                PairMappings.Clear();
                SelectedPairMapping = default;
            }

            await CreatePairMappings();
        }

        private void Save(object parameter)
        {
            if (!SettingsView.SettingsAreValid())
            {
                return;
            }

            if (!LinguisticOptionsAreActive() && !ContinueWithDisabledLinguisticOptions())
            {
                return;
            }

            SaveChanges = true;
            _translationOptions.GroupId = _groupId;
            _translationOptions.PairMappings = [.. PairMappings];
            _translationOptions.ProviderSettings.AutosendFeedback = SettingsView.AutosendFeedback;
            _translationOptions.ProviderSettings.ResendDrafts = SettingsView.ResendDrafts;
            _translationOptions.ProviderSettings.IncludeTags = SettingsView.IncludeTags;
            _translationOptions.ProviderSettings.UseCustomName = SettingsView.UseCustomName;
            _translationOptions.ProviderSettings.CustomName = SettingsView.CustomName;
            _translationOptions.ProviderSettings.UsePrelookup = SettingsView.UsePreLookup;
            _translationOptions.ProviderSettings.PreLookupFilePath = SettingsView.PreLookupFilePath;
            _translationOptions.ProviderSettings.UsePostLookup = SettingsView.UsePostLookup;
            _translationOptions.ProviderSettings.PostLookupFilePath = SettingsView.PostLookupFilePath;
            CloseEventRaised.Invoke();
        }

        private async void SignInAgain(object parameter)
        {
            var serviceName = _translationOptions.PluginVersion switch
            {
                PluginVersion.LanguageWeaverCloud => Constants.CloudService,
                PluginVersion.LanguageWeaverEdge => Constants.EdgeService,
                _ => null
            };

            if (serviceName is null)
            {
                return;
            }

            var credentialsMainViewModel = new CredentialsMainViewModel(_translationOptions);
            var credentialsMainView = new CredentialsMainView { DataContext = credentialsMainViewModel };
            credentialsMainViewModel.CloseEventRaised += credentialsMainView.Close;
            credentialsMainViewModel.SelectLanguageWeaverServiceCommand.Execute(serviceName);
            credentialsMainView.ShowDialog();

            if (!credentialsMainViewModel.SaveChanges)
            {
                return;
            }

            if (ApplicationInitializer.CredentialStore is not null)
            {
                CredentialManager.UpdateCredentials(ApplicationInitializer.CredentialStore, _translationOptions);
            }

            // The mappings were built from the previous account's engines, so discard them and rebuild from
            // the API for whoever just signed in. Rebuilding in place rather than closing keeps the window
            // open, so the new account's engines and settings can actually be chosen.
            _translationOptions.PairMappings?.Clear();
            _translationOptions.GroupId = null;
            _selectedGroup = null;
            Groups = [];

            // CreatePairMappings preserves any existing mapping whose display name and language codes still
            // match, which is right for a language-mapping refresh but wrong here: those objects carry the
            // previous account's engines. Drop them so every pair is rebuilt from the new account's resources.
            PairMappings = [];
            SelectedPairMapping = default;
            InitializeSettingsView();
            OnPropertyChanged(nameof(SettingsView));
            await LoadGroups();
            await CreatePairMappings();
        }

        private async void SwitchGroup(CloudGroup group)
        {
            var previousGroup = _selectedGroup;
            var previousMappings = PairMappings;

            _selectedGroup = group;
            _groupId = group.Id;
            // Existing mappings hold the previous group's models and would otherwise be kept.
            PairMappings = [];
            SelectedPairMapping = default;
            if (!await CreatePairMappings())
            {
                _selectedGroup = previousGroup;
                _groupId = previousGroup?.Id;
                PairMappings = previousMappings;
            }

            OnPropertyChanged(nameof(SelectedGroup));
        }
    }
}