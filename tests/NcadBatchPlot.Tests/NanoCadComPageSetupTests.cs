using System.Reflection;
using Xunit;

namespace NcadBatchPlot.Tests;

public class NanoCadComPageSetupTests
{
    private const string Namespace = "ZwcadBatchPlot.";
    private static readonly (double X1, double Y1, double X2, double Y2) SavedWindow = (1, 2, 301, 202);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachFileUsesItsOwnWindowWithoutOpeningThePdfViewer(bool hasSavedWindow)
    {
        var document = new PlotDocument(hasSavedWindow);
        var firstWindow = (10d, 20d, 310d, 220d);
        var secondWindow = (510d, 520d, 810d, 720d);

        PlotSheet(document, firstWindow, "first.pdf");
        PlotSheet(document, secondWindow, "second.pdf");

        Assert.Collection(document.Plot.Outputs,
            sheet => Assert.Equal(("first.pdf", firstWindow, false), sheet),
            sheet => Assert.Equal(("second.pdf", secondWindow, false), sheet));
        Assert.Equal(hasSavedWindow ? new[] { SavedWindow } : [], document.ActiveLayout.Settings.PlotAreas);
        Assert.True(document.ActiveLayout.Settings.RunPDFApp);
    }

    [Fact]
    public void LayoutWindowsAndViewerSettingAreRestoredAfterPlotFailure()
    {
        var document = new PlotDocument(hasSavedWindow: true);
        var anotherSavedWindow = (20d, 30d, 320d, 230d);
        document.ActiveLayout.Settings.PlotAreas.Add(anotherSavedWindow);
        document.Plot.Succeeds = false;

        var failure = Assert.Throws<TargetInvocationException>(
            () => PlotSheet(document, (510, 520, 810, 720), "failed.pdf"));

        Assert.IsType<InvalidOperationException>(failure.InnerException);
        Assert.Equal(("failed.pdf", (510d, 520d, 810d, 720d), false), Assert.Single(document.Plot.Outputs));
        Assert.Equal(new[] { SavedWindow, anotherSavedWindow }, document.ActiveLayout.Settings.PlotAreas);
        Assert.True(document.ActiveLayout.Settings.RunPDFApp);
    }

    [Fact]
    public void SavedAutoCadPreferenceCannotOpenMergedFilesInNanoCad()
    {
        var settingsType = NanoCadPrintRouteTests.PluginType(Namespace + "AppSettings");
        var settings = Activator.CreateInstance(settingsType);
        settingsType.GetProperty("OpenMergedPdfAfterMerge")!.SetValue(settings, true);
        var effective = settingsType.GetProperty("ShouldOpenMergedPdfAfterMerge", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(effective);
        Assert.Equal(false, effective.GetValue(settings));

        var graph = new PluginCallGraph(TestPaths.PluginPath);
        var callers = graph.FindTransitiveCallers(Namespace + "AppSettings::get_ShouldOpenMergedPdfAfterMerge");
        Assert.Contains(callers, method => method.StartsWith(Namespace + "BatchPlotForm::", StringComparison.Ordinal));
        Assert.Contains(callers, method => method.StartsWith(Namespace + "RectangleBatchPlotForm::", StringComparison.Ordinal));
    }

    private static void PlotSheet(
        PlotDocument document,
        (double X1, double Y1, double X2, double Y2) window,
        string path)
    {
        var plot = NanoCadPrintRouteTests.PluginType(Namespace + "NanoCadComPlot");
        var setupType = NanoCadPrintRouteTests.PluginType(Namespace + "NanoCadComPageSetup");
        var setup = Activator.CreateInstance(setupType);
        setupType.GetProperty("LayoutName")!.SetValue(setup, "Model");
        setupType.GetProperty("DeviceName")!.SetValue(setup, "Internal PDF Plotter");
        setupType.GetProperty("WindowMinX")!.SetValue(setup, window.X1);
        setupType.GetProperty("WindowMinY")!.SetValue(setup, window.Y1);
        setupType.GetProperty("WindowMaxX")!.SetValue(setup, window.X2);
        setupType.GetProperty("WindowMaxY")!.SetValue(setup, window.Y2);

        var snapshot = plot.GetMethod("CaptureLayout")!.Invoke(null, [document, "Model"])!;
        try
        {
            plot.GetMethod("ApplyPageSetup")!.Invoke(null, [document, setup, true]);
            plot.GetMethod("PlotToFile")!.Invoke(null, [document, "Internal PDF Plotter", path]);
        }
        finally
        {
            snapshot.GetType().GetMethod("Restore")!.Invoke(snapshot, null);
        }
    }

    // Public fixture members are called by the plugin's dynamic COM call sites. The plot settings
    // getter returns a copy, and edits only take effect when the copy is assigned back to the layout.
    public sealed class PlotDocument
    {
        public PlotDocument(bool hasSavedWindow)
        {
            if (hasSavedWindow)
            {
                ActiveLayout.Settings.PlotAreas.Add(SavedWindow);
            }

            Plot = new PlotObject(ActiveLayout);
        }

        public Layout ActiveLayout { get; } = new();
        public PlotObject Plot { get; }
    }

    public sealed class PlotObject(Layout layout)
    {
        public CustomSettingsByLayout CustomPlotSettings { get; } = new();
        public List<(string Path, (double, double, double, double) Window, bool OpensViewer)> Outputs { get; } = [];
        public bool Succeeds { get; set; } = true;

        public bool PlotToFile(string path, string device)
        {
            var settings = layout.Settings;
            Outputs.Add((path, settings.PlotAreas[0], settings.RunPDFApp));
            return Succeeds;
        }
    }

    public sealed class CustomSettingsByLayout
    {
        public CustomSettings this[Layout layout]
        {
            get => layout.Settings.Copy();
            set => layout.Settings = value.Copy();
        }
    }

    public sealed class CustomSettings
    {
        public List<(double, double, double, double)> PlotAreas { get; } = [];
        public bool RunPDFApp { get; set; } = true;

        public CustomSettings Copy()
        {
            var clone = new CustomSettings { RunPDFApp = RunPDFApp };
            clone.PlotAreas.AddRange(PlotAreas);
            return clone;
        }
    }

    public sealed class Layout
    {
        public string Name => "Model";
        public string ConfigName { get; set; } = "";
        public string CanonicalMediaName { get; set; } = "";
        public int PaperUnits { get; set; }
        public int PlotType { get; set; }
        public int PlotRotation { get; set; }
        public bool UseStandardScale { get; set; }
        public int StandardScale { get; set; }
        public bool CenterPlot { get; set; }
        public string StyleSheet { get; set; } = "";
        public bool PlotWithLineweights { get; set; }
        public CustomSettings Settings { get; set; } = new();

        public void RefreshPlotDeviceInfo() { }

        public void SetWindowToPlot(double[] lowerLeft, double[] upperRight)
        {
            // nanoCAD retains the original window when its PlotAreas collection is nonempty.
            if (Settings.PlotAreas.Count == 0)
            {
                Settings.PlotAreas.Add((lowerLeft[0], lowerLeft[1], upperRight[0], upperRight[1]));
            }
        }
    }
}
