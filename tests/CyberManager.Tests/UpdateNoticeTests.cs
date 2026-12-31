using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class UpdateNoticeTests
{
    private static UpdateCheckResult Release(string notes) => new(
        new Version(1, 0), new Version(2, 0), "v2.0",
        "https://github.com/CyberGems/CyberManager/releases/tag/v2.0",
        "https://github.com/CyberGems/CyberManager/releases/download/v2.0/CyberManager-Setup-v2.0.exe",
        "CyberManager-Setup-v2.0.exe", new string('a', 64), null, true, "UpdateAvailable", $"### Highlights\n{notes}");

    [Fact]
    public Task UpdateNotice_IdentifiesCyberManagerAndBoundsLongReleaseNotes() => OnSta(() =>
    {
        var notice = new UpdateNoticeWindow();
        try
        {
            var notes = string.Join("\n",
                Enumerable.Range(1, 40).Select(i => $"- Release note {i} with enough text to wrap onto a second line in the card"));
            var release = Release(notes);

            foreach (var language in Languages.All)
            {
                using (Strings.UseLanguage(language))
                {
                    notice.Render(release, UpdatePhase.Available, default, false, null);
                    Assert.Equal($"CyberManager · {Strings.T("UpdateAvailableTitle")}", notice.Title);
                }
            }

            using (Strings.UseLanguage(Languages.English))
            {
                notice.Render(release, UpdatePhase.Available, default, false, null);
                Assert.Equal("CyberManager", AutomationProperties.GetName(notice.BrandWordmark));
                Assert.Equal(Strings.T("UpdateHighlights"), AutomationProperties.GetName(notice.NotesScroll));
                Assert.Equal(40, notice.NotesList.Items.Count);
                Assert.True(notice.PrimaryButton.IsDefault);
                Assert.Equal("Enter", AutomationProperties.GetAcceleratorKey(notice.PrimaryButton));
                Assert.Equal("Esc", AutomationProperties.GetAcceleratorKey(notice.LaterButton));
                var laterHint = Assert.IsType<StackPanel>(notice.LaterButton.Content);
                Assert.Contains(laterHint.Children.OfType<Border>(), chip =>
                    chip.Child is TextBlock { Text: "Esc" });
                var primaryHint = Assert.IsType<StackPanel>(notice.PrimaryButton.Content);
                Assert.Contains(primaryHint.Children.OfType<Border>(), chip =>
                    chip.Child is System.Windows.Shapes.Path);
                Assert.Equal(Strings.T("UpdateNow"), notice.PrimaryButtonText.Text);
            }

            var root = notice.CardBorder;
            root.Measure(new Size(520, 2000));
            root.Arrange(new Rect(0, 0, 520, root.DesiredSize.Height));
            root.UpdateLayout();
            Assert.True(notice.NotesScroll.ActualHeight <= 360.5,
                $"Release notes grew to {notice.NotesScroll.ActualHeight} instead of scrolling inside their box.");
            Assert.True(root.DesiredSize.Height <= 640,
                $"The notice stretched to {root.DesiredSize.Height} with long release notes.");
        }
        finally
        {
            notice.Close();
        }
    });

    [Fact]
    public Task UpdateNotice_ShadowRendersInsideItsWindowBufferWithoutClipping() => OnSta(() =>
    {
        var notice = new UpdateNoticeWindow();
        try
        {
            ThemeManager.FillResources(notice.Resources, AppTheme.CyberManager, AccentTints.DefaultId);
            using (Strings.UseLanguage(Languages.English))
            {
                notice.Render(Release("- Note"), UpdatePhase.Available, default, false, null);
            }

            var root = Assert.IsType<Grid>(notice.Content);
            root.Measure(new Size(520, 2000));
            root.Arrange(new Rect(0, 0, 520, root.DesiredSize.Height));
            root.UpdateLayout();

            var width = 520;
            var height = (int)Math.Ceiling(root.DesiredSize.Height);
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var pixels = new byte[width * height * 4];
            bitmap.CopyPixels(pixels, width * 4, 0);
            int Alpha(int x, int y) => pixels[(y * width + x) * 4 + 3];

            for (var x = 0; x < width; x++)
            {
                Assert.True(Alpha(x, 0) == 0, $"Shadow clipped at the top edge (x={x}).");
                Assert.True(Alpha(x, height - 1) == 0, $"Shadow clipped at the bottom edge (x={x}).");
            }
            for (var y = 0; y < height; y++)
            {
                Assert.True(Alpha(0, y) == 0, $"Shadow clipped at the left edge (y={y}).");
                Assert.True(Alpha(width - 1, y) == 0, $"Shadow clipped at the right edge (y={y}).");
            }

            var shadowVisible = false;
            for (var y = 0; y < height && !shadowVisible; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var inCard = x >= 20 && x < width - 20 && y >= 20 && y < height - 20;
                    if (!inCard && Alpha(x, y) > 0) { shadowVisible = true; break; }
                }
            }
            Assert.True(shadowVisible, "The notice shadow did not render.");
        }
        finally
        {
            notice.Close();
        }
    });

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception ex) { completion.SetException(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
