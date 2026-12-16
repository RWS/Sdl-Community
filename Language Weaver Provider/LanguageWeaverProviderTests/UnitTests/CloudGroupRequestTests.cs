using System.Net.Http;
using System.Threading.Tasks;
using LanguageWeaverProvider.Services;
using Xunit;

namespace LanguageWeaverProviderTests.UnitTests
{
    /// <summary>
    /// CRQ-47279: the Cloud API answers 403 to a user in several groups unless each request names one of them.
    /// </summary>
    public class CloudGroupRequestTests
    {
        [Theory]
        [InlineData("v4/accounts/account/subscriptions/language-pairs", "group-1", "group-1")]
        [InlineData("v4/accounts/account/subscriptions/language-pairs", null, null)]
        // Must keep working after the user loses access to the saved group or signs in as someone else.
        [InlineData("v4/accounts/users/self", "group-1", null)]
        [InlineData("v4/accounts/api-credentials/self", "group-1", null)]
        public async Task SendRequest_NamesTheSelectedGroup_ExceptWhenIdentifyingTheUser(string path, string groupId, string sentGroup)
        {
            using var api = new FakeCloudApi(_ => (200, "{}"));

            await Service.SendRequest(HttpMethod.Get, api.BaseUri + path, api.CreateToken(groupId));

            Assert.Equal(("/" + path, sentGroup), Assert.Single(api.Requests));
        }
    }
}