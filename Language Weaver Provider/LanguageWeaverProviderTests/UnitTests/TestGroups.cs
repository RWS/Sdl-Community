using System;
using System.Collections.Generic;
using System.Linq;
using LanguageWeaverProvider.Model;

namespace LanguageWeaverProviderTests.UnitTests
{
    internal static class TestGroups
    {
        /// <summary>Groups from a comma-separated list; each one's id equals its name.</summary>
        public static List<CloudGroup> Named(string names) =>
            names.Split([','], StringSplitOptions.RemoveEmptyEntries).Select(name => new CloudGroup { Id = name, Name = name }).ToList();
    }
}