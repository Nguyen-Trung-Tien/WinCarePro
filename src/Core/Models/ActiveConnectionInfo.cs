using System;
using WinCarePro.Services;

namespace WinCarePro.Models;

public class ActiveConnectionInfo
{
    public string Protocol { get; set; } = "";
    public string LocalAddress { get; set; } = "";
    public string ForeignAddress { get; set; } = "";
    public string RemoteAddress => ForeignAddress;
    public string State { get; set; } = "";
    public string DisplayState => State.T();
    public string ProcessName { get; set; } = "";
    public int Pid { get; set; }
    public string ProcessId => $"PID: {Pid}";

    public string StateBadgeBgHex => (State?.ToUpper() == "ESTABLISHED" || State?.ToUpper() == "LISTEN" || State?.ToUpper() == "LISTENING")
        ? "#2310B981"
        : "#238B5CF6";

    public string StateBadgeFgHex => (State?.ToUpper() == "ESTABLISHED" || State?.ToUpper() == "LISTEN" || State?.ToUpper() == "LISTENING")
        ? "#FF10B981"
        : "#FF8B5CF6";
}
