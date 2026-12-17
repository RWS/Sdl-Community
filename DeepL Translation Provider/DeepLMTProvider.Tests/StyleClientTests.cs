using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web;
using Newtonsoft.Json;
using Sdl.Community.DeepLMTProvider.Client;
using Xunit;

namespace DeepLMTProvider.Tests
{
    public class StyleClientTests
    {
        // Pages like DeepL: 0-based page, never more than 10 styles per page, whatever page_size asks for
        private static Func<string, Task<HttpResponseMessage>> ServerWithStyles(int count) => path =>
        {
            var query = HttpUtility.ParseQueryString(new Uri("https://api.deepl.com" + path).Query);
            var page = int.Parse(query["page"] ?? "0");
            var styles = Enumerable.Range(0, count).Skip(page * 10).Take(10)
                .Select(i => new { style_id = $"id{i}", name = $"Style {i}", language = "de" });

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonConvert.SerializeObject(new { style_rules = styles }))
            });
        };

        [Theory]
        [InlineData(25)]
        [InlineData(20)] // a full last page
        public async Task GetStyles_MoreThanOnePageOfStyles_ReturnsAllOfThem(int count)
        {
            // Act
            var styles = await StyleClient.GetStyles(ServerWithStyles(count));

            // Assert
            Assert.Equal(Enumerable.Range(0, count).Select(i => $"id{i}"), styles.Select(s => s.ID));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task GetStyles_SecondPageFails_ReturnsTheFirstPage(bool networkError)
        {
            // Arrange
            var server = ServerWithStyles(20);
            Func<string, Task<HttpResponseMessage>> send = path =>
            {
                if (!path.Contains("page=1")) return server(path);
                if (networkError) throw new HttpRequestException("No such host is known.");
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("") });
            };

            // Act
            var styles = await StyleClient.GetStyles(send);

            // Assert
            Assert.Equal(10, styles.Count);
        }
    }
}
