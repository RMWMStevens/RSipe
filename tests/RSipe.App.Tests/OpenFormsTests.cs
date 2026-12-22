using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>
/// The open-forms rules of the admin Ingredients page (docs/features/wide-layout.md): the order of opening, the
/// active form, what a wide window closes, and the add form giving way unless its own call runs.
/// </summary>
public sealed class OpenFormsTests
{
    [Fact]
    public void RowOpened_OpenedAgain_MovesToTheEnd()
    {
        var forms = new OpenForms();
        forms.RowOpened(1, wide: false, addCallRunning: false);
        forms.RowOpened(2, wide: false, addCallRunning: false);

        Assert.Equal(2, forms.ActiveId(id => true));

        forms.RowOpened(1, wide: false, addCallRunning: false);

        Assert.Equal(1, forms.ActiveId(id => true));
        Assert.Equal(2, forms.Count);
    }

    [Fact]
    public void ActiveId_LastOpenedRowGone_ReturnsTheOneBefore()
    {
        var forms = new OpenForms();
        forms.RowOpened(1, wide: false, addCallRunning: false);
        forms.RowOpened(2, wide: false, addCallRunning: false);

        var active = forms.ActiveId(id => id != 2);

        Assert.Equal(1, active);
    }

    [Fact]
    public void ActiveId_AddFormGaveWay_SkipsItsId()
    {
        var forms = new OpenForms();
        forms.StartAdd(wide: false);
        forms.RowOpened(5, wide: true, addCallRunning: false);

        Assert.False(forms.Adding);
        Assert.False(forms.IsOpen(OpenForms.AddFormId));
        Assert.Equal(5, forms.ActiveId(id => true));
        Assert.Equal(0, forms.ActiveId(id => false)); // the gave-way add form does not count as active
    }

    // With nothing left in the list, a narrow window moves the focus after a save or a remove again.
    [Fact]
    public void RowClosed_AfterTheAddFormGaveWay_LeavesNoForm()
    {
        var forms = new OpenForms();
        forms.StartAdd(wide: false);
        forms.RowOpened(5, wide: true, addCallRunning: false);

        forms.RowClosed(5);

        Assert.Equal(0, forms.Count);
    }

    [Fact]
    public void RowOpened_Wide_ClosesTheOtherRows()
    {
        var forms = new OpenForms();
        forms.RowOpened(1, wide: false, addCallRunning: false);
        forms.RowOpened(2, wide: false, addCallRunning: false);

        forms.RowOpened(3, wide: true, addCallRunning: false);

        Assert.False(forms.IsOpen(1));
        Assert.False(forms.IsOpen(2));
        Assert.True(forms.IsOpen(3));
        Assert.Equal(1, forms.Count);
    }

    [Fact]
    public void WentWide_SeveralFormsOpen_KeepsTheActiveOne()
    {
        var forms = new OpenForms();
        forms.RowOpened(1, wide: false, addCallRunning: false);
        forms.RowOpened(2, wide: false, addCallRunning: false);
        forms.StartAdd(wide: false);

        forms.WentWide(id => true);

        Assert.Equal(1, forms.Count);
        Assert.True(forms.IsOpen(OpenForms.AddFormId));
        Assert.True(forms.Adding);
        Assert.Equal(OpenForms.AddFormId, forms.ActiveId(id => true));
    }

    [Fact]
    public void WentWide_RowIsActive_ClosesTheAddForm()
    {
        var forms = new OpenForms();
        forms.StartAdd(wide: false);
        forms.RowOpened(2, wide: false, addCallRunning: false);

        forms.WentWide(id => true);

        Assert.Equal(1, forms.Count);
        Assert.True(forms.IsOpen(2));
        Assert.False(forms.Adding);
        Assert.Equal(2, forms.ActiveId(id => true));
    }

    [Fact]
    public void RowClosed_OpenForm_LeavesTheList()
    {
        var forms = new OpenForms();
        forms.RowOpened(1, wide: false, addCallRunning: false);

        forms.RowClosed(1);

        Assert.False(forms.IsOpen(1));
        Assert.Equal(0, forms.Count);
        Assert.Equal(0, forms.ActiveId(id => true));
    }

    [Fact]
    public void CloseAdd_OpenAddForm_LeavesTheList()
    {
        var forms = new OpenForms();
        forms.StartAdd(wide: false);

        forms.CloseAdd();

        Assert.False(forms.Adding);
        Assert.False(forms.IsOpen(OpenForms.AddFormId));
        Assert.Equal(0, forms.Count);
    }

    [Fact]
    public void RowOpened_Wide_RowWithCallRunning_LeavesTheListAndComesBack()
    {
        var forms = new OpenForms();
        forms.RowOpened(1, wide: false, addCallRunning: false);

        // Another form opens on a wide window: row 1 leaves the list, also while its own call is still running.
        forms.RowOpened(2, wide: true, addCallRunning: false);

        Assert.False(forms.IsOpen(1));

        // The call ends with the form still open: the row comes back through Opened.
        forms.RowOpened(1, wide: true, addCallRunning: false);

        Assert.True(forms.IsOpen(1));
        Assert.False(forms.IsOpen(2));
        Assert.Equal(1, forms.ActiveId(id => true));
    }

    [Fact]
    public void RowOpened_Wide_AddFormGivesWay()
    {
        var forms = new OpenForms();
        forms.StartAdd(wide: false);

        forms.RowOpened(5, wide: true, addCallRunning: false);

        Assert.False(forms.Adding);
    }

    [Fact]
    public void RowOpened_Wide_AddCallRunning_AddFormStaysOpen()
    {
        var forms = new OpenForms();
        forms.StartAdd(wide: false);

        forms.RowOpened(5, wide: true, addCallRunning: true);

        Assert.True(forms.Adding);
        Assert.Equal(5, forms.ActiveId(id => true));
    }

    [Fact]
    public void TakeColumnBack_AddCallEndedWithFormOpen_TakesTheColumnBack()
    {
        var forms = new OpenForms();
        forms.StartAdd(wide: false);
        forms.RowOpened(5, wide: true, addCallRunning: true);

        forms.TakeColumnBack(wide: true, id => true);

        Assert.Equal(OpenForms.AddFormId, forms.ActiveId(id => true));
    }

    [Fact]
    public void TakeColumnBack_AddFormAlreadyActive_ChangesNothing()
    {
        var forms = new OpenForms();
        forms.StartAdd(wide: false);

        forms.TakeColumnBack(wide: true, id => true);

        Assert.Equal(1, forms.Count);
        Assert.Equal(OpenForms.AddFormId, forms.ActiveId(id => true));
    }

    [Fact]
    public void StartAdd_Wide_AlreadyOpen_KeepsItAndTakesTheColumn()
    {
        var forms = new OpenForms();
        forms.StartAdd(wide: false);
        forms.RowOpened(5, wide: false, addCallRunning: false);

        var kept = forms.StartAdd(wide: true);

        Assert.True(kept);
        Assert.Equal(OpenForms.AddFormId, forms.ActiveId(id => true));
        Assert.Equal(2, forms.Count);
    }

    [Fact]
    public void StartAdd_Closed_OpensTheAddForm()
    {
        var forms = new OpenForms();

        var kept = forms.StartAdd(wide: false);

        Assert.False(kept);
        Assert.True(forms.Adding);
        Assert.Equal(OpenForms.AddFormId, forms.ActiveId(id => true));
    }
}
