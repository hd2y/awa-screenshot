using System.Runtime.CompilerServices;
using AwAUI.Threading;

namespace Snap;

// Desktop backends may not install a SynchronizationContext. Return to the
// owning dispatcher after asynchronous capture, file and clipboard operations.
internal readonly struct UIThread(IDispatcher dispatcher) : INotifyCompletion
{
    public UIThread GetAwaiter() => this;
    public bool IsCompleted => dispatcher.CheckAccess();
    public void OnCompleted(Action continuation) => dispatcher.Post(continuation);
    public void GetResult() => dispatcher.VerifyAccess();
}
