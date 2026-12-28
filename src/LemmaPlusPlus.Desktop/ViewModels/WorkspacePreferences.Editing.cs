using CommunityToolkit.Mvvm.ComponentModel;

namespace LemmaPlusPlus.Desktop.ViewModels;

public sealed partial class WorkspacePreferences
{
    [ObservableProperty] public partial bool PartialErase { get; set; }
    [ObservableProperty] public partial bool StraightenOnHold { get; set; }
    public const string DefaultKeys = "PEVHDLCM";
    private string _toolKeys = DefaultKeys;
    public string ToolKeys
    {
        get => _toolKeys;
        set
        {
            if (value is { Length: 8 } && value.All(c => c is >= 'A' and <= 'Z' && c != 'F') &&
                value.Distinct().Count() == value.Length)
                SetProperty(ref _toolKeys, value);
        }
    }

    public void Reassign(int index, char key)
    {
        var letters = ToolKeys.ToCharArray();
        int other = ToolKeys.IndexOf(key);
        if (other >= 0)
            letters[other] = letters[index];
        letters[index] = key;
        ToolKeys = new string(letters);
    }
}
