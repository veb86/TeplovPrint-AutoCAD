using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Xunit;

namespace NcadBatchPlot.Tests;

public class CommandIntegrationTests
{
    [Fact]
    public void PackagedCuixUsesRegisteredCommandsInOrder()
    {
        using var archive = System.IO.Compression.ZipFile.OpenRead(
            Path.Combine(Path.GetDirectoryName(TestPaths.PluginPath)!, "TeplovPrint.cuix"));
        System.Xml.Linq.XElement Read(string name)
        {
            using var stream = archive.GetEntry(name + ".cui")!.Open();
            return System.Xml.Linq.XElement.Load(stream);
        }

        using var dll = File.OpenRead(TestPaths.PluginPath);
        using var assembly = new PEReader(dll);
        var registered = ReadCommandNames(assembly.GetMetadataReader()).ToArray();
        var expected = new[] { "ZBP_SHOW_PANEL", "ZBP_ADD_TITLE_BLOCK", "ZBP_MANAGE_LIBRARY",
            null, "ZBP_SETTINGS", "ZBP_SHORTCUT_SETTINGS", "ZBP_ABOUT" };
        var macros = Read("MenuGroup").Descendants("MenuMacro").ToDictionary(m => m.Attribute("UID")!.Value);
        foreach (var id in expected.OfType<string>())
        {
            Assert.Contains(id, registered);
            var macro = macros[id].Element("Macro")!;
            Assert.Equal("^C^C_" + id, macro.Element("Command")!.Value);
            Assert.NotNull(archive.GetEntry(macro.Element("LargeImage")!.Attribute("Name")!.Value));
        }

        Assert.Equal(expected, Read("RibbonRoot").Descendants("RibbonRow").Single().Elements()
            .Select(e => e.Name == "RibbonSeparator" ? null : e.Attribute("MenuMacroID")!.Value));
        foreach (var (root, item) in new[] { ("ToolbarRoot", "ToolbarButton"), ("PopMenuRoot", "PopMenuItem") })
        {
            Assert.Equal(expected, Read(root).Descendants(item).Select(e =>
                (bool)e.Attribute("IsSeparator")! ? null : e.Descendants("MacroRef").Single().Attribute("MenuMacroID")!.Value));
        }
    }

    [Fact]
    public void NanoCadReceivesNativeConfirmationAfterPickOnly()
    {
        Assert.True(ZwcadBatchPlot.SelectionMousePolicy.InterceptRightClick(picked: false));
        Assert.False(ZwcadBatchPlot.SelectionMousePolicy.InterceptRightClick(picked: true));
    }

    [Fact]
    public void StartupDoesNotCallTheCadMenuInstaller()
    {
        var graph = new PluginCallGraph(TestPaths.PluginPath);
        const string startup = "ZwcadBatchPlot.BatchPlotCommands::Initialize";

        Assert.True(graph.Contains(startup));
        Assert.Null(graph.FindPath(startup, "ZwcadBatchPlot.CadMenuInstaller::Install"));
    }

    [Fact]
    public void CommandGuideListsEveryRegisteredCommand()
    {
        using var stream = File.OpenRead(TestPaths.PluginPath);
        using var assembly = new PEReader(stream);
        var metadata = assembly.GetMetadataReader();
        var registered = ReadCommandNames(metadata).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        var documented = Regex.Matches(File.ReadAllText(TestPaths.CommandGuidePath), @"(?m)^\|([^|]+)\|")
            .SelectMany(row => Regex.Matches(row.Groups[1].Value, @"`([^`]+)`"))
            .Select(command => command.Groups[1].Value)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.NotEmpty(registered);
        Assert.Equal(registered, documented);
    }

    private static IEnumerable<string> ReadCommandNames(MetadataReader metadata)
    {
        foreach (var handle in metadata.CustomAttributes)
        {
            var attribute = metadata.GetCustomAttribute(handle);
            if (attribute.Parent.Kind != HandleKind.MethodDefinition || attribute.Constructor.Kind != HandleKind.MemberReference)
            {
                continue;
            }

            var constructor = metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
            if (constructor.Parent.Kind != HandleKind.TypeReference)
            {
                continue;
            }

            var type = metadata.GetTypeReference((TypeReferenceHandle)constructor.Parent);
            if (!metadata.StringComparer.Equals(type.Name, "CommandMethodAttribute"))
            {
                continue;
            }

            var arguments = metadata.GetBlobReader(attribute.Value);
            arguments.ReadUInt16(); // Custom attribute prolog before the command name.
            yield return arguments.ReadSerializedString() ?? throw new InvalidDataException("A registered command has no name.");
        }
    }
}
