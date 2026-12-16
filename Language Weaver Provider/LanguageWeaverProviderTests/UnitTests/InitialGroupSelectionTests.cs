using LanguageWeaverProvider.ViewModel;
using Xunit;

namespace LanguageWeaverProviderTests.UnitTests
{
    /// <summary>CRQ-47279: the API lists a user's groups in varying order, so the first choice must not depend on it.</summary>
    public class InitialGroupSelectionTests
    {
        [Theory]
        [InlineData("Sales", "Sales,Default Group,Pro", "Sales")]
        [InlineData(null, "Sales,Default Group,Pro", "Default Group")]
        [InlineData("no longer a member", "Sales,Default Group,Pro", "Default Group")]
        [InlineData(null, "Sales,Pro", "Pro")]
        [InlineData(null, "Pro,Sales", "Pro")]
        [InlineData(null, "Sales", null)]
        [InlineData("Sales", "Sales", null)]
        [InlineData(null, "", null)]
        public void SelectInitialGroup_PrefersSavedThenDefaultThenName(string savedGroupId, string groupNames, string expected)
        {
            Assert.Equal(expected, PairMappingViewModel.SelectInitialGroup(TestGroups.Named(groupNames), savedGroupId)?.Name);
        }
    }
}