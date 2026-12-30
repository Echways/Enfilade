namespace Enfilade;

internal sealed class SheetGuard
{
    private readonly List<Form> _forms = [];

    public bool Dirty => _forms.Exists(form => form.IsDirty);

    public bool Busy => _forms.Exists(form => form.IsBusy);

    public bool Closing { get; set; }


    public bool PermitSaveClose(Form saved)
    {
        if (Closing || _forms.Exists(form => form != saved && (form.IsDirty || form.IsBusy)))
            return false;
        Closing = true;
        return true;
    }

    public void Watch(Form form) => _forms.Add(form);

    public void Forget(Form form) => _forms.Remove(form);
}
