namespace RSipe.Client.Services;

/// <summary>
/// The forms that are open on the admin Ingredients page, in the order they were opened: a row's id, or
/// <see cref="AddFormId"/> for the add form. On a phone they can be several; a wide window shows the last one
/// that is still there (<see cref="ActiveId"/>) and closes the others. Docs: docs/features/wide-layout.md.
/// </summary>
public sealed class OpenForms
{
    /// <summary>The id of the add form in the list of open forms.</summary>
    public const int AddFormId = -1;

    private readonly List<int> _open = [];
    private bool _adding;

    /// <summary>True while the add form is open.</summary>
    public bool Adding => _adding;

    /// <summary>The number of forms in the list.</summary>
    public int Count => _open.Count;

    /// <summary>True when the row's form is in the list; a search keeps such a row, so it does not drop what was typed.</summary>
    public bool IsOpen(int id) => _open.Contains(id);

    /// <summary>
    /// The active form: the last one opened that is still there, 0 when none is. The add form counts while it is
    /// open; a row counts while <paramref name="rowIsListed"/> says the list still holds it.
    /// </summary>
    public int ActiveId(Func<int, bool> rowIsListed)
    {
        for (var index = _open.Count - 1; index >= 0; index--)
        {
            var id = _open[index];
            if (id == AddFormId ? _adding : rowIsListed(id))
                return id;
        }

        return 0;
    }

    /// <summary>Opens the form, or marks it as opened last when it is open already.</summary>
    private void Activate(int id)
    {
        _open.Remove(id);
        _open.Add(id);
    }

    /// <summary>
    /// The window went wide: keeps the form that is open and was opened last and closes the others, and closes the
    /// add form when a row's form is the one kept.
    /// </summary>
    public void WentWide(Func<int, bool> rowIsListed)
    {
        var keep = ActiveId(rowIsListed);
        _open.Clear();
        if (keep != 0)
        {
            _open.Add(keep);
        }

        if (_adding && keep != AddFormId)
        {
            _adding = false;
        }
    }

    /// <summary>
    /// A row's form opened. On a wide window the other rows leave the list (a row whose own call is still running
    /// stays open in its row, but leaves the list too, and comes back through here when the call ends with the form
    /// still open), and the add form gives way, unless the add form's own call is still running.
    /// </summary>
    public void RowOpened(int id, bool wide, bool addCallRunning)
    {
        Activate(id);
        if (wide)
        {
            _open.RemoveAll(open => open != id && open != AddFormId);
        }

        if (wide && !addCallRunning)
        {
            _adding = false;
        }
    }

    /// <summary>A row's form closed (Close, a saved change, a removal): it leaves the list.</summary>
    public void RowClosed(int id) => _open.Remove(id);

    /// <summary>
    /// Opens the add form. Returns true when it was open already on a wide window: the page then keeps what was
    /// typed and only moves the focus to the form.
    /// </summary>
    public bool StartAdd(bool wide)
    {
        if (_adding && wide)
        {
            Activate(AddFormId);
            return true;
        }

        _adding = true;
        Activate(AddFormId);
        return false;
    }

    /// <summary>Closes the add form: it leaves the list.</summary>
    public void CloseAdd()
    {
        _adding = false;
        _open.Remove(AddFormId);
    }

    /// <summary>
    /// A call of the add form ended with the form still open (a refusal, a failure): on a wide window it takes the
    /// column back when another form is the active one, so its message shows.
    /// </summary>
    public void TakeColumnBack(bool wide, Func<int, bool> rowIsListed)
    {
        if (_adding && wide && ActiveId(rowIsListed) != AddFormId)
        {
            Activate(AddFormId);
        }
    }
}
