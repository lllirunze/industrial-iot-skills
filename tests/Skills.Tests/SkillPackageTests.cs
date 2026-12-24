using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace Skills.Tests;

public class SkillPackageTests
{
    private static string Root([CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "../../skills"));

    [Fact]
    public void ExactlyFourEntrypoints()
    {
        var entries = Directory.GetFiles(Root(), "SKILL.md", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Root(), path).Replace('\\', '/')).Order();
        Assert.Equal(new[] { "architecture/SKILL.md", "development/SKILL.md", "quality/SKILL.md", "troubleshooting/SKILL.md" }, entries);
    }

    [Theory]
    [InlineData("architecture")]
    [InlineData("development")]
    [InlineData("quality")]
    [InlineData("troubleshooting")]
    public void IsolatedBundleHasMetadataAndLocalResources(string name)
    {
        var source = Path.Combine(Root(), name);
        var temp = Directory.CreateTempSubdirectory("iot-skill-");
        try
        {
            var bundle = Path.Combine(temp.FullName, ".dsh", "skills", name);
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var destination = Path.Combine(bundle, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(file, destination);
            }

            var entry = Path.Combine(bundle, "SKILL.md");
            var text = File.ReadAllText(entry).ReplaceLineEndings("\n");
            Assert.Matches($@"\A---\nname: {name}\ndescription: [^\n]+\n---\n", text);
            Assert.Contains("C42", text);
            var indexed = new HashSet<string> { entry };
            foreach (var file in Directory.EnumerateFiles(bundle, "*.md", SearchOption.AllDirectories))
            {
                foreach (Match link in Regex.Matches(File.ReadAllText(file), @"\[[^\]]+\]\(([^)]+)\)"))
                {
                    var target = link.Groups[1].Value.Split('#')[0];
                    if (target == "" || target.StartsWith("https://"))
                    {
                        continue;
                    }

                    Assert.False(Path.IsPathRooted(target), target);
                    var path = Path.GetFullPath(target, Path.GetDirectoryName(file)!);
                    Assert.StartsWith(bundle + Path.DirectorySeparatorChar, path);
                    Assert.True(File.Exists(path), path);
                    if (file == entry)
                    {
                        indexed.Add(path);
                    }
                }
            }
            Assert.True(indexed.Count > 1);
            Assert.All(Directory.GetFiles(bundle, "*", SearchOption.AllDirectories), file => Assert.Contains(file, indexed));
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }
}
