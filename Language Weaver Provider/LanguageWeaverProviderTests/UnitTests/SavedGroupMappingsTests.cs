using LanguageWeaverProvider.ViewModel;
using Xunit;

namespace LanguageWeaverProviderTests.UnitTests
{
    /// <summary>CRQ-47279: saved mappings hold their group's models, which another group may not be allowed to use.</summary>
    public class SavedGroupMappingsTests
    {
        [Theory]
        [InlineData("Sales", "Sales,Pro", false)]
        [InlineData("Sales", "Default Group,Pro", true)]
        [InlineData("Sales", "Sales", false)]
        [InlineData("Sales", "Pro", true)]
        // Saved without a group: the models are those of the only group, or of Default Group.
        [InlineData(null, "Sales", false)]
        [InlineData(null, "Default Group,Pro", false)]
        [InlineData(null, "Sales,Pro", true)]
        [InlineData(null, "", false)]
        public void SavedMappingsAreFromAnotherGroup(string savedGroupId, string groupNames, bool expected)
        {
            Assert.Equal(expected, PairMappingViewModel.SavedMappingsAreFromAnotherGroup(TestGroups.Named(groupNames), savedGroupId));
        }
    }
}