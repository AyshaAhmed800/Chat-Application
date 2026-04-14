namespace ChatApplication.Models;

public class SilentOps
{
    public string ID { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    // Machine Receipt Fields
    public bool IsSent { get; set; }             // Single Tick
    public bool IsReceivedByMachine { get; set; } // Double Tick
    public bool IsReadByPilot { get; set; }      // Blue Tick

    // Pilot Receipt Fields
    public int PilotReceiptRequest { get; set; }  // 1 = Required, 0 = Not
    public int? PilotReceiptResponse { get; set; } // 1 = Yes, 0 = No
    public string sTTN { get; set; } = string.Empty;
    public string dTTN { get; set; } = string.Empty;
}
