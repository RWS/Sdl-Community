using System.Linq;
using System.Threading.Tasks;
using LanguageWeaverProvider;
using LanguageWeaverProvider.Services;
using Xunit;

namespace LanguageWeaverProviderTests.UnitTests
{
    /// <summary>
    /// CRQ-47279: the user's own record lists group ids only, and the group search lists the whole account by name.
    /// Shapes recorded from the production API on 2026-12-16.
    /// </summary>
    public class CloudGroupListTests
    {
        private const string TwoGroups = "{\"accountId\":\"37\",\"userRole\":\"ADMIN\",\"groups\":[{\"id\":\"id-2\"},{\"id\":\"id-1\"}]}";
        private const string OneGroup = "{\"accountId\":\"37\",\"groups\":[{\"id\":\"id-1\"}]}";
        private const string NoGroups = "{\"accountId\":\"37\"}";
        private const string AccountGroups =
            "{\"totalCount\":3,\"groups\":[{\"id\":\"id-0\",\"name\":\"Default Group\",\"active\":\"yes\"},{\"id\":\"id-1\",\"name\":\"Test Group\",\"active\":\"yes\"},{\"id\":\"id-2\",\"name\":\"Test Group 2\",\"active\":\"yes\"}]}";

        [Theory]
        [InlineData(AuthenticationType.CloudStudio, "/v4/accounts/users/self")]
        [InlineData(AuthenticationType.CloudAPI, "/v4/accounts/api-credentials/self")]
        public async Task GetGroups_SeveralGroups_ReturnsOnlyTheUsersOwnByName(AuthenticationType authenticationType, string selfPath)
        {
            using var api = new FakeCloudApi(path => (200, path == selfPath ? TwoGroups : AccountGroups));

            var groups = await CloudService.GetGroups(api.CreateToken(), authenticationType);

            Assert.Equal(["id-1:Test Group", "id-2:Test Group 2"], groups.Select(group => $"{group.Id}:{group.Name}"));
            // Without a group the search itself is rejected for a user in several groups.
            Assert.Contains(api.Requests, request => request.Path.StartsWith("/v4/accounts/account/groups/search") && request.Group == "id-2");
        }

        [Theory]
        [InlineData(OneGroup, 1)]
        [InlineData(NoGroups, 0)]
        public async Task GetGroups_NothingToChoose_DoesNotLookUpNames(string self, int count)
        {
            using var api = new FakeCloudApi(_ => (200, self));

            var groups = await CloudService.GetGroups(api.CreateToken(), AuthenticationType.CloudStudio);

            Assert.Equal(count, groups.Count);
            Assert.Single(api.Requests);
        }

        [Fact]
        public async Task GetGroups_NamesUnavailable_FallsBackToIds()
        {
            using var api = new FakeCloudApi(path => path.EndsWith("/self") ? (200, TwoGroups) : (403, string.Empty));

            var groups = await CloudService.GetGroups(api.CreateToken(), AuthenticationType.CloudStudio);

            Assert.Equal(["id-1", "id-2"], groups.Select(group => group.Name));
        }

        [Fact]
        public async Task GetGroups_NameOnALaterPage_IsFound()
        {
            using var api = new FakeCloudApi(path => (200, path.EndsWith("/self") ? TwoGroups
                : path.Contains("pageNumber=1&") ? "{\"totalCount\":101,\"groups\":[{\"id\":\"id-1\",\"name\":\"Test Group\"}]}"
                : path.Contains("pageNumber=2&") ? "{\"totalCount\":101,\"groups\":[{\"id\":\"id-2\",\"name\":\"Test Group 2\"}]}"
                : "{\"totalCount\":101,\"groups\":[]}"));

            var groups = await CloudService.GetGroups(api.CreateToken(), AuthenticationType.CloudStudio);

            Assert.Equal(["Test Group", "Test Group 2"], groups.Select(group => group.Name));
        }
    }
}