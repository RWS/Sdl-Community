using System.Net.Http;
using LanguageWeaverProvider;
using LanguageWeaverProvider.Model;
using LanguageWeaverProvider.Services;
using Xunit;

namespace LanguageWeaverProviderTests.UnitTests
{
    /// <summary>
    /// Studio shows only the outermost message of a failed batch task, which was "One or more errors occurred."
    /// </summary>
    public class TranslationErrorTests
    {
        [Fact]
        public void FailedTranslation_ReportsTheApiError()
        {
            var error = Assert.Throws<HttpRequestException>(() => Translate(500, "Model is down"));

            Assert.Equal("500 Internal Server Error: Model is down", error.Message);
        }

        [Theory]
        [InlineData("{\"errors\":[{\"code\":1815,\"description\":\"Invalid group: group-1\"}]}", true)]
        // Sent to a user in several groups when the project names none and they are not in Default Group.
        [InlineData("", true)]
        [InlineData("{\"errors\":[{\"code\":1000,\"description\":\"Not allowed\"}]}", false)]
        public void ForbiddenTranslation_TellsHowToUpdateTheGroup_WhenTheGroupIsTheCause(string body, bool isGroupError)
        {
            var error = Assert.Throws<HttpRequestException>(() => Translate(403, body));

            Assert.Equal(isGroupError ? PluginResources.Translation_GroupNotUsable : $"403 Forbidden: {body}", error.Message);
        }

        private static void Translate(int status, string body)
        {
            using var api = new FakeCloudApi(_ => (status, body));
            var pair = new PairMapping { SourceCode = "eng", TargetCode = "ger", SelectedModel = new PairModel { Model = "generic" } };

            new PlainTextBatchTranslator(new CloudTranslationEngine(), () => api.CreateToken())
                .Translate([TestSegmentBuilder.New().Text("Hello").Build()], pair);
        }
    }
}