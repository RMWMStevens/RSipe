using RSipe.Client.Services;

namespace RSipe.App.Tests;

public sealed class LineDraftTests
{
    [Fact]
    public void CopyFrom_ImportedLineMarkedToCheck_TakesTheMarkOfTheEditedCopy()
    {
        var line = new LineDraft { ToCheck = true };
        var edited = line.Copy();
        edited.ToCheck = false;

        line.CopyFrom(edited);

        Assert.False(line.ToCheck);
    }
}
