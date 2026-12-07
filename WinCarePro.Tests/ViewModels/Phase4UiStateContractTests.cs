using System.Threading.Tasks;
using WinCarePro.Core.Models;
using WinCarePro.ViewModels;
using Xunit;

namespace WinCarePro.Tests.ViewModels;

public class Phase4UiStateContractTests
{
    private sealed class TestableViewModel : ViewModelBase
    {
    }

    [Fact]
    public void UpdateCollectionState_DistinguishesEmptyAndFilteredEmpty()
    {
        var vm = new TestableViewModel();
        Assert.True(vm.IsPopulated);

        vm.UpdateCollectionState(totalCount: 0, filteredCount: 0, hasActiveFilter: false);
        Assert.True(vm.IsEmpty);
        Assert.False(vm.IsFilteredEmpty);
        Assert.False(vm.IsPopulated);

        vm.UpdateCollectionState(totalCount: 10, filteredCount: 0, hasActiveFilter: true);
        Assert.False(vm.IsEmpty);
        Assert.True(vm.IsFilteredEmpty);
        Assert.False(vm.IsPopulated);

        vm.UpdateCollectionState(totalCount: 10, filteredCount: 3, hasActiveFilter: true);
        Assert.False(vm.IsEmpty);
        Assert.False(vm.IsFilteredEmpty);
        Assert.True(vm.IsPopulated);
    }

    [Fact]
    public void ApplyErrorResult_And_ClearErrorState_ManageErrorContract()
    {
        var vm = new TestableViewModel { IsLoading = true };
        var fail = OperationResult.Fail("Network unreachable", ErrorCodes.NetOffline);
        fail.CorrelationId = "corr-test-123";

        vm.ApplyErrorResult(fail);

        Assert.False(vm.IsLoading);
        Assert.True(vm.HasError);
        Assert.Equal(ErrorCodes.NetOffline, vm.ErrorCode);
        Assert.Equal("corr-test-123", vm.CorrelationId);
        Assert.False(string.IsNullOrWhiteSpace(vm.ErrorMessage));
        Assert.False(vm.IsPopulated);

        vm.ClearErrorState();

        Assert.False(vm.HasError);
        Assert.Equal(string.Empty, vm.ErrorCode);
        Assert.Equal(string.Empty, vm.CorrelationId);
        Assert.True(vm.IsPopulated);
    }

    [Fact]
    public async Task SettingsViewModel_DirtyStateGuard_RespectsConfirmLeaveHandler()
    {
        var vm = new SettingsViewModel();
        Assert.False(vm.HasUnsavedChanges);
        Assert.True(await vm.ConfirmLeaveAsync());

        vm.MarkDirty();
        Assert.True(vm.HasUnsavedChanges);

        vm.ConfirmLeaveHandler = () => Task.FromResult(false);
        Assert.False(await vm.ConfirmLeaveAsync());
        Assert.True(vm.HasUnsavedChanges);

        vm.ConfirmLeaveHandler = () => Task.FromResult(true);
        Assert.True(await vm.ConfirmLeaveAsync());
        Assert.False(vm.HasUnsavedChanges);
    }
}
