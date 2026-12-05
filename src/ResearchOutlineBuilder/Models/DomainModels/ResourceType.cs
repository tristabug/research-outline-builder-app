namespace ResearchOutlineBuilder.Models
{
    // The kinds of resources. Also used as the discriminator column for the Resources table.
    public enum ResourceType
    {
        JournalArticle,
        NewsArticle,
        Media,
        Placeholder
    }
}
