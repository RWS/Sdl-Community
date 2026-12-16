namespace LanguageWeaverProvider.Model
{
    public class CloudGroup
    {
        public string Id { get; set; }

        public string Name { get; set; }

        // Read by screen readers as the dropdown item.
        public override string ToString() => Name;
    }
}