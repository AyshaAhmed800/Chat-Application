namespace ChatApplication.Common;

public class Contact
{
    public string Name { get; set; } = string.Empty;
    public string InstanceId { get; set; } = string.Empty;
    public string LocalPort { get; set; } = "9000";
    public bool IsOnline { get; set; } = true;
}