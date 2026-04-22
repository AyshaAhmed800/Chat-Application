using Salaros.Configuration;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace ChatApplication.Common;

public sealed class IniConfigService //Sealed Classes are those classes Which cannot be inherited
{
    private readonly ConfigParser config;
    public const string ConfigPath = "Config.inf";
    private const string InstancesSection = "Instances";

    public IniConfigService()
    {
        if (!File.Exists(ConfigPath))
            File.AppendAllText(ConfigPath, "[Network]\n[App]\n");

        config = new ConfigParser(ConfigPath);

        EnsureValue("Network", "LocalIp", "127.0.0.1");
        EnsureValue("Network", "LocalPort", "9000");
        EnsureValue("Network", "RemoteIp", "127.0.0.1");
        EnsureValue("Network", "RemotePort", "9001");
        EnsureValue("App", "InstanceId", "InstanceA");
       
    }
    public List<Contact> LoadContacts()
    {
        var contacts = new List<Contact>();

        if (!File.Exists(ConfigPath))
            return contacts;

        var lines = File.ReadAllLines(ConfigPath);
        string currentSection = "";
        Contact? currentContact = null;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();

            if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
            {
                currentSection = trimmed.TrimStart('[').TrimEnd(']');
                if (currentSection.StartsWith("Contact_"))
                {
                    currentContact = new Contact { Name = currentSection.Replace("Contact_", "") };
                    contacts.Add(currentContact);
                }
                else
                {
                    currentContact = null;
                }
            }
            else if (currentContact != null && trimmed.Contains("="))
            {
                var parts = trimmed.Split('=');
                string key = parts[0].Trim();
                string value = parts[1].Trim();

                if (key == "InstanceId") currentContact.InstanceId = value;
                else if (key == "LocalPort") currentContact.LocalPort = value;
                else if (key == "IsOnline") currentContact.IsOnline = value == "true";
            }
        }

        return contacts;
    }

    public void SaveContact(Contact contact)
    {
        var lines = File.ReadAllLines(ConfigPath).ToList();
        bool inSection = false;
        var newLines = new List<string>();

        foreach (var line in lines)
        {
            if (line.Trim().StartsWith($"[Contact_{contact.Name}]"))
            {
                inSection = true;
                continue;
            }
            if (inSection && line.Trim().StartsWith("["))
            {
                inSection = false;
            }
            if (!inSection)
            {
                newLines.Add(line);
            }
        }

        // Add the new contact section
        newLines.Add($"");
        newLines.Add($"[Contact_{contact.Name}]");
        newLines.Add($"Name={contact.Name}");
        newLines.Add($"InstanceId={contact.InstanceId}");
        newLines.Add($"LocalPort={contact.LocalPort}");
        newLines.Add($"IsOnline={contact.IsOnline}");

        File.WriteAllLines(ConfigPath, newLines);
        System.Diagnostics.Debug.WriteLine($"Saved contact: {contact.Name}");
    }

    
    private void EnsureValue(string section, string key, string defaultValue)
    {
        var value = config.GetValue(section, key, defaultValue);
        if (string.IsNullOrWhiteSpace(value))
            value = defaultValue;

        config.SetValue(section, key, value);
        config.Save();
    }
    public string LocalIp
    {
        get => config.GetValue("Network", "LocalIp", "127.0.0.1");
        set {config.SetValue("Network", "LocalIp", value);config.Save();}
    }
    public string LocalPort
    {
        get => config.GetValue("Network", "LocalPort", "9000");
        set {config.SetValue("Network", "LocalPort", value);config.Save();}
    }
    public string RemoteIp
    {
        get => config.GetValue("Network", "RemoteIp", "127.0.0.1");
        set {config.SetValue("Network", "RemoteIp", value);config.Save();}
    }
    public string RemotePort
    {
        get => config.GetValue("Network", "RemotePort", "9001");
        set {config.SetValue("Network", "RemotePort", value);config.Save();}
    }
    public string InstanceId
    {
        get => config.GetValue("App", "InstanceId", "InstanceA");
        set {config.SetValue("App", "InstanceId", value);config.Save();}
    
    }
    public void SetInstanceId(string instanceId)
    {
        config.SetValue("App", "InstanceId", instanceId);
        config.Save();
    }

    /// <summary>
    /// Loads all instance configurations from Config.inf.
    /// </summary>
    public List<InstanceConfig> LoadInstances()
    {
        var list = new List<InstanceConfig>();

        // Read raw config file manually
        var lines = File.ReadAllLines(ConfigPath);
        string currentSection = "";

        foreach (var line in lines)
        {
            var trimmed = line.Trim();

            // Check for section header [SectionName]
            if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
            {
                currentSection = trimmed.TrimStart('[').TrimEnd(']');
            }
            // Check for instance sections
            else if (currentSection.StartsWith("Instance") && trimmed.Contains("="))
            {
                // This is a key-value pair inside an Instance section
                if (!list.Any(x => x.Name == currentSection))
                {
                    var instance = new InstanceConfig
                    {
                        Name = currentSection,
                        LocalIp = config.GetValue(currentSection, "LocalIp", "127.0.0.1"),
                        LocalPort = config.GetValue(currentSection, "LocalPort", "9000"),
                        RemoteIp = config.GetValue(currentSection, "RemoteIp", "127.0.0.1"),
                        RemotePort = config.GetValue(currentSection, "RemotePort", "9001")
                    };
                    list.Add(instance);
                }
            }
        }

        return list;
    }
    
    /// </summary>
    public void SaveInstances(IEnumerable<InstanceConfig> instances)
    {
        var names = new List<string>();
        foreach (var instance in instances)
        {
            names.Add(instance.Name);
            config.SetValue(instance.Name, "LocalIp", instance.LocalIp);
            config.SetValue(instance.Name, "LocalPort", instance.LocalPort);
            config.SetValue(instance.Name, "RemoteIp", instance.RemoteIp);
            config.SetValue(instance.Name, "RemotePort", instance.RemotePort);
        }
        config.SetValue("Instances", "Names", string.Join(", ", names));
        config.Save();
    }

    private void EnsureInstanceSection(string name)
    {
        config.SetValue(name, "LocalIp", config.GetValue(name, "LocalIp", "127.0.0.1"));
        config.SetValue(name, "LocalPort", config.GetValue(name, "LocalPort", "9000"));
        config.SetValue(name, "RemoteIp", config.GetValue(name, "RemoteIp", "127.0.0.1"));
        config.SetValue(name, "RemotePort", config.GetValue(name, "RemotePort", "9001"));
        config.Save();
    }
}
