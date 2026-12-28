using Xunit;

namespace SiloAI.Tests;

/// <summary>
/// Migrations are written by hand in this repository (a <c>.cs</c>, a <c>.Designer.cs</c> and an updated
/// model snapshot), so the pieces must stay consistent. These tests read the repository files (they locate
/// the root by <c>SiloAI.slnx</c> and do nothing away from the source tree).
/// </summary>
public class MigrationContractTests
{
    private const string Marker = "#pragma warning disable 612, 618";

    private static string? MigrationsFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SiloAI.slnx")))
            dir = dir.Parent;

        return dir is null ? null : Path.Combine(dir.FullName, "SiloAI.Domains", "Migrations");
    }

    private static string Body(string text) => text[text.IndexOf(Marker, StringComparison.Ordinal)..];

    [Fact]
    public void The_latest_migrations_designer_describes_exactly_the_model_snapshot()
    {
        var folder = MigrationsFolder();

        if (folder is null) return;

        var latest = Directory.GetFiles(folder, "*.Designer.cs")
            .OrderBy(Path.GetFileName, StringComparer.Ordinal)
            .Last();

        var snapshot = File.ReadAllText(Path.Combine(folder, "AiApiContextModelSnapshot.cs"));

        Assert.Equal(Body(snapshot), Body(File.ReadAllText(latest)));
    }

    [Fact]
    public void Every_migration_since_workspaces_has_a_designer_with_its_own_id_and_class()
    {
        var folder = MigrationsFolder();

        if (folder is null) return;

        var migrations = Directory.GetFiles(folder, "*.cs")
            .Select(Path.GetFileName)
            .Where(name => name is not null
                           && !name.EndsWith(".Designer.cs", StringComparison.Ordinal)
                           && !name.StartsWith("AiApiContextModelSnapshot", StringComparison.Ordinal)
                           && string.CompareOrdinal(name, "20261201090000") >= 0)
            .ToList();

        Assert.NotEmpty(migrations);

        foreach (var file in migrations)
        {
            var id = Path.GetFileNameWithoutExtension(file!);
            var designerPath = Path.Combine(folder, id + ".Designer.cs");

            Assert.True(File.Exists(designerPath), $"{id} has no Designer file.");

            var designer = File.ReadAllText(designerPath);
            var className = id[(id.IndexOf('_') + 1)..];

            Assert.Contains($"[Migration(\"{id}\")]", designer);
            Assert.Contains($"partial class {className}", designer);
            Assert.Contains($"partial class {className}", File.ReadAllText(Path.Combine(folder, file!)));
        }
    }

    [Fact]
    public void Migration_ids_are_unique_and_ordered_by_their_timestamp()
    {
        var folder = MigrationsFolder();

        if (folder is null) return;

        var ids = Directory.GetFiles(folder, "*.Designer.cs")
            .Select(path => Path.GetFileName(path)![..^".Designer.cs".Length])
            .ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());

        foreach (var id in ids)
            Assert.True(long.TryParse(id[..14], out _), $"{id} must start with a 14-digit timestamp.");
    }
}
