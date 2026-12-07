using System.Threading.Tasks;

namespace WinCarePro.ViewModels;

/// <summary>
/// Contract for ViewModels or Pages with unsaved edits that require user confirmation
/// before navigating away or closing the main window.
/// </summary>
public interface IDirtyStateGuard
{
    bool HasUnsavedChanges { get; }
    Task<bool> ConfirmLeaveAsync();
}
