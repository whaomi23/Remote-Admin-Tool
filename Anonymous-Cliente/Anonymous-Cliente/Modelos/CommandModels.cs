using System;
using Newtonsoft.Json;

namespace Anonymous_Cliente.Modelos
{
    public class BaseCommand
    {
        [JsonProperty("type")] public string Type { get; set; }
        [JsonProperty("guid")] public string Guid { get; set; }
        [JsonProperty("action")] public string Action { get; set; }
    }

    public class MouseCommand : BaseCommand
    {
        [JsonProperty("x")] public double? X { get; set; }
        [JsonProperty("y")] public double? Y { get; set; }
        [JsonProperty("button")] public string Button { get; set; }
    }

    public class ControlCommand : BaseCommand
    {
    }

    public class SystemCommand : BaseCommand
    {
        // Comandos de sistema: shutdown, restart, logout, lock, open_calc, open_notepad, screenshot, sysinfo
    }
}


