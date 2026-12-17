using NLog;
using Sdl.Community.DeepLMTProvider.Client;
using Sdl.Community.DeepLMTProvider.Extensions;
using Sdl.Community.DeepLMTProvider.Helpers;
using Sdl.Community.DeepLMTProvider.Model;
using Sdl.Community.DeepLMTProvider.Notifications;
using Sdl.Core.Globalization;
using Sdl.LanguagePlatform.Core;
using Sdl.LanguagePlatform.TranslationMemory;
using Sdl.LanguagePlatform.TranslationMemoryApi;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Sdl.Community.DeepLMTProvider.Studio
{
    public class DeepLMtTranslationProviderLanguageDirection : ITranslationProviderLanguageDirection
    {
        private readonly DeepLTranslationProviderClient _connecter;
        private readonly DeepLMtTranslationProvider _deepLMtTranslationProvider;
        private readonly LanguagePair _languageDirection;
        private readonly LanguagePairOptions _languagePairOptions;
        private readonly Logger _logger = Log.GetLogger(nameof(DeepLMtTranslationProviderLanguageDirection));
        private readonly DeepLTranslationOptions _options;

        public DeepLMtTranslationProviderLanguageDirection(DeepLMtTranslationProvider deepLMtTranslationProvider, LanguagePair languageDirection, DeepLTranslationProviderClient connecter)
        {
            _deepLMtTranslationProvider = deepLMtTranslationProvider;
            _languageDirection = languageDirection;
            _options = deepLMtTranslationProvider.Options;
            _connecter = connecter;

            _languagePairOptions =
                _options?.LanguagePairOptions?.FirstOrDefault(lpo => lpo.LanguagePair.Equals(languageDirection));
        }

        public bool CanReverseLanguageDirection => throw new NotImplementedException();

        CultureCode ITranslationProviderLanguageDirection.SourceLanguage => _languageDirection.SourceCulture;
        CultureCode ITranslationProviderLanguageDirection.TargetLanguage => _languageDirection.TargetCulture;
        public ITranslationProvider TranslationProvider => _deepLMtTranslationProvider;

        public ImportResult[] AddOrUpdateTranslationUnits(TranslationUnit[] translationUnits, int[] previousTranslationHashes, ImportSettings settings)
        {
            throw new NotImplementedException();
        }

        public ImportResult[] AddOrUpdateTranslationUnitsMasked(TranslationUnit[] translationUnits, int[] previousTranslationHashes, ImportSettings settings, bool[] mask)
        {
            throw new NotImplementedException();
        }

        public ImportResult AddTranslationUnit(TranslationUnit translationUnit, ImportSettings settings)
        {
            throw new NotImplementedException();
        }

        public ImportResult[] AddTranslationUnits(TranslationUnit[] translationUnits, ImportSettings settings)
        {
            throw new NotImplementedException();
        }

        public ImportResult[] AddTranslationUnitsMasked(TranslationUnit[] translationUnits, ImportSettings settings, bool[] mask)
        {
            throw new NotImplementedException();
        }

        public SearchResults SearchSegment(SearchSettings settings, Segment segment)
        {
            throw new NotImplementedException();
        }

        public SearchResults[] SearchSegments(SearchSettings settings, Segment[] segments)
        {
            throw new NotImplementedException();
        }

        public SearchResults[] SearchSegmentsMasked(SearchSettings settings, Segment[] segments, bool[] mask)
        {
            throw new NotImplementedException();
        }

        public SearchResults SearchText(SearchSettings settings, string segment)
        {
            throw new NotImplementedException();
        }

        public SearchResults SearchTranslationUnit(SearchSettings settings, TranslationUnit translationUnit)
        {
            throw new NotImplementedException();
        }

        public SearchResults[] SearchTranslationUnits(SearchSettings settings, TranslationUnit[] translationUnits)
        {
            throw new NotImplementedException();
        }

        public SearchResults[] SearchTranslationUnitsMasked(SearchSettings settings, TranslationUnit[] translationUnits,
            bool[] mask)
        {
            // bug LG-15128 where mask parameters are true for both CM and the actual TU to be updated which cause an unnecessary call for CM segment
            var noOfResults = mask.Length;

            var results = new List<SearchResults>(noOfResults);
            var preTranslateList = new List<PreTranslateSegment>(noOfResults);

            int i;
            for (i = 0; i < noOfResults; i++)
            {
                results.Add(null);
                preTranslateList.Add(null);
            }

            i = 0;
            foreach (var tu in translationUnits)
            {
                if (mask[i])
                {
                    var preTranslate = new PreTranslateSegment
                    {
                        SearchSettings = settings,
                        TranslationUnit = tu
                    };
                    preTranslateList.RemoveAt(i);
                    preTranslateList.Insert(i, preTranslate);
                }
                i++;
            }

            if (preTranslateList.Count <= 0) return results.ToArray();

            var translatedSegments = TranslateSegments(preTranslateList);
            var preTranslateSearchResults = GetPreTranslationSearchResults(translatedSegments);

            foreach (var result in preTranslateSearchResults)
            {
                if (result == null) continue;

                var index = preTranslateSearchResults.IndexOf(result);
                results.RemoveAt(index);
                results.Insert(index, result);
            }

            return results.ToArray();
        }

        public ImportResult UpdateTranslationUnit(TranslationUnit translationUnit)
        {
            throw new NotImplementedException();
        }

        public ImportResult[] UpdateTranslationUnits(TranslationUnit[] translationUnits)
        {
            throw new NotImplementedException();
        }

        // Plain text carries no tags; sending it with XML/HTML tag handling only makes
        // DeepL parse it as markup, so a literal & or < fails the request.
        public static TagFormat EffectiveTagHandling(bool sendPlainText, TagFormat tagHandling) =>
            sendPlainText ? TagFormat.None : tagHandling;

        private TagFormat TagHandling => EffectiveTagHandling(_options.SendPlainText, _options.TagHandling);

        public static DeepLSettings BuildSettings(DeepLTranslationOptions options, LanguagePairOptions languagePairOptions) =>
            new(languagePairOptions?.Formality ?? Formality.Default,
                languagePairOptions?.SelectedGlossary?.Id,
                EffectiveTagHandling(options.SendPlainText, options.TagHandling),
                options.SplitSentenceHandling,
                options.PreserveFormatting,
                options.IgnoreTagsParameter,
                languagePairOptions?.ModelType ?? ModelType.Prefer_Quality_Optimized,
                languagePairOptions?.SelectedStyle?.ID,
                languagePairOptions?.SelectedStyle?.Language);

        private string ApplyBeforeTranslationSettings(Segment newSeg)
        {
            if (_options.SendPlainText) return newSeg.ToPlain().RemoveTags();

            var tagPlacer = new DeepLTranslationProviderTagPlacer(newSeg, TagHandling);
            return tagPlacer.PreparedSourceText;
        }

        private SearchResult CreateSearchResult(Segment segment, Segment translation)
        {
            var tu = new TranslationUnit
            {
                SourceSegment = segment.Duplicate(),//this makes the original source segment, with tags, appear in the search window
                TargetSegment = translation
            };

            tu.ResourceId = new PersistentObjectToken(tu.GetHashCode(), Guid.Empty);

            //maybe this we need to add the score which Christine  requested
            //
            var score = 0; //score to 0...change if needed to support scoring
            tu.Origin = TranslationUnitOrigin.Nmt;
            var searchResult = new SearchResult(tu)
            {
                TranslationProposal = new TranslationUnit(tu),
                ScoringResult = new ScoringResult
                {
                    BaseScore = score
                }
            };
            tu.ConfirmationLevel = ConfirmationLevel.Draft;

            return searchResult;
        }

        // Tagged sources get their tags back from the reply; the rest take the reply as text
        public static Segment BuildTarget(Segment sourceSegment, string reply, TagFormat tagHandling, bool sendPlainText, CultureCode targetCulture)
        {
            if (sourceSegment.HasTags && !sendPlainText)
                return new DeepLTranslationProviderTagPlacer(sourceSegment, tagHandling).GetTaggedSegment(reply);

            var translation = new Segment(targetCulture);
            translation.Add(MarkupText.Decode(reply, tagHandling));
            return translation;
        }

        private List<SearchResults> GetPreTranslationSearchResults(List<PreTranslateSegment> preTranslateList)
        {
            var resultsList = new List<SearchResults>(preTranslateList.Capacity);

            for (var i = 0; i < resultsList.Capacity; i++) resultsList.Add(null);

            foreach (var preTranslate in preTranslateList.Where(preTranslate => preTranslate != null))
            {
                var plainTranslation = preTranslate.PlainTranslation;
                if (plainTranslation == null) continue;

                var sourceSegment = preTranslate.TranslationUnit.SourceSegment.Duplicate();
                var translation = BuildTarget(sourceSegment, plainTranslation, TagHandling, _options.SendPlainText, _languageDirection.TargetCulture);
                if (sourceSegment.HasTags && !_options.SendPlainText) preTranslate.TranslationSegment = translation;

                var searchResult = CreateSearchResult(sourceSegment, translation);
                var results = new SearchResults
                {
                    SourceSegment = sourceSegment
                };
                results.Add(searchResult);

                var index = preTranslateList.IndexOf(preTranslate);
                resultsList.RemoveAt(index);
                resultsList.Insert(index, results);
            }

            return resultsList;
        }

        private (string Translation, string ErrorMessage) LookupDeepL(string sourceText) =>
            _connecter.Translate(_languageDirection, sourceText, BuildSettings(_options, _languagePairOptions));

        private List<PreTranslateSegment> TranslateSegments(List<PreTranslateSegment> preTranslateSegments)
        {
            foreach (var segment in preTranslateSegments.Where(segment => segment != null))
            {
                var newSeg = segment.TranslationUnit.SourceSegment.Duplicate();

                var sourceText = ApplyBeforeTranslationSettings(newSeg);

                segment.SourceText = sourceText;
            }

            var errorMessages = new List<ErrorItem>();
            Parallel.ForEach(preTranslateSegments, segment =>
            {
                if (segment == null) return;

                if (!_options.ResendDraft &&
                    segment.TranslationUnit.ConfirmationLevel != ConfirmationLevel.Unspecified) return;

                var (translation, errorMessage) = LookupDeepL(segment.SourceText);
                segment.PlainTranslation = translation;
                if (errorMessage is not null)
                    errorMessages.Add(new ErrorItem
                    {
                        Id = int.Parse(segment.TranslationUnit.DocumentSegmentPair.Properties.Id.ToString()),
                        Message = errorMessage
                    });
            });

            if (!errorMessages.Any())
                return preTranslateSegments;

            errorMessages = errorMessages.OrderBy(em => em.Id).ToList();

            LogErrors(errorMessages);
            NotificationService.Show(errorMessages);

            return  preTranslateSegments;
        }

        private void LogErrors(List<ErrorItem> errorMessages)
        {
            foreach (var errorMessage in errorMessages)
                _logger.Error($"{errorMessage.Id}: {errorMessage.Message}");
        }
    }
}