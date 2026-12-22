using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.System.JobObjects;

namespace iMirror.App.Native;

/// <summary>
/// Ties child processes to this app. Windows closes the last job handle even when the app crashes or is
/// killed, so the engine can never outlive it. An exit handler could not guarantee that.
/// </summary>
internal sealed class JobObject : IDisposable
{
    private readonly SafeFileHandle handle;

    public unsafe JobObject()
    {
        handle = PInvoke.CreateJobObject(null, null);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastPInvokeError());

        var limits = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
        limits.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
        if (!PInvoke.SetInformationJobObject(new Windows.Win32.Foundation.HANDLE(handle.DangerousGetHandle()),
            JOBOBJECTINFOCLASS.JobObjectExtendedLimitInformation, &limits, (uint)sizeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION)))
        {
            int error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            throw new Win32Exception(error);
        }
    }

    public void Assign(Process process)
    {
        if (!PInvoke.AssignProcessToJobObject(handle, process.SafeHandle))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    public void Dispose() => handle.Dispose();
}
