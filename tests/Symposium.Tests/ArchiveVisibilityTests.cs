using Symposium.Query.Projections;
using Symposium.Storage;
using Xunit;

namespace Symposium.Tests;

public class ArchiveVisibilityTests
{
    [Fact]
    public void OnlyExplicitlyPublishedArchivesBypassApproval()
    {
        var rows = new[]
        {
            new articles { id = 1, title_year = "2018", pre_type = "97", pap_status = "0", paper_approved = false, legacy_archive_published = true },
            new articles { id = 2, title_year = "2019", pre_type = "98", pap_status = "0", paper_approved = false, legacy_archive_published = true },
            new articles { id = 3, title_year = "2018", pre_type = "97", pap_status = "3", paper_approved = false, legacy_archive_published = true },
            new articles { id = 4, title_year = "2018", pre_type = "97", pap_status = "0", paper_approved = false },
            new articles { id = 5, title_year = "2026", pre_type = "97", pap_status = "0", paper_approved = false },
            new articles { id = 6, title_year = "2026", pre_type = "116", pap_status = "0", paper_approved = true }
        }.AsQueryable();

        Assert.Equal(new[] { 1, 2, 6 }, rows.PublishedArticles().Select(a => a.id));
        Assert.Equal(new[] { 1 }, rows.PublishedArticles("2018", orals: true).Select(a => a.id));
        Assert.Equal(new[] { 2 }, rows.PublishedArticles("2019", posters: true).Select(a => a.id));
        Assert.Empty(rows.PublishedArticles(presentation: true));
    }
}
