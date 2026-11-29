using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace FlaskHelper;

public sealed class FlaskDataFiles
{
    public Dictionary<string, FlaskActions> UniqueFlaskNames { get; private set; } = new();
    public Dictionary<string, FlaskActions> FlaskTypes { get; private set; } = new();
    public Dictionary<string, FlaskActions> FlaskMods { get; private set; } = new();
    public Dictionary<string, string> Buff1 { get; private set; } = new();
    public Dictionary<string, string> Buff2 { get; private set; } = new();
    public Dictionary<TriggerKind, IReadOnlyDictionary<string, int>> Debuffs { get; private set; } = new();

    public static FlaskDataFiles Load(string directory, Action<string> log)
    {
        var files = new FlaskDataFiles();

        var flaskInfo = Read<FlaskInfoFile>(Path.Combine(directory, "flaskinfo.json"), log);
        if (flaskInfo != null)
        {
            files.UniqueFlaskNames = flaskInfo.UniqueFlaskNames ?? new Dictionary<string, FlaskActions>();
            files.FlaskTypes = flaskInfo.FlaskTypes ?? new Dictionary<string, FlaskActions>();
            files.FlaskMods = flaskInfo.FlaskMods ?? new Dictionary<string, FlaskActions>();
        }

        var buffs = Read<BuffFile>(Path.Combine(directory, "FlaskBuffDetails.json"), log);
        if (buffs != null)
        {
            files.Buff1 = buffs.FlaskNameToBuffConversion ?? new Dictionary<string, string>();
            files.Buff2 = buffs.FlaskNameToBuffConversion2 ?? new Dictionary<string, string>();
        }

        var debuffs = Read<DebuffFile>(Path.Combine(directory, "debuffPanel.json"), log);
        if (debuffs != null)
        {
            var map = new Dictionary<TriggerKind, IReadOnlyDictionary<string, int>>();
            Add(map, TriggerKind.Bleeding, debuffs.Bleeding);
            Add(map, TriggerKind.CorruptingBlood, debuffs.Corruption);
            Add(map, TriggerKind.Poisoned, debuffs.Poisoned);
            Add(map, TriggerKind.Frozen, debuffs.Frozen);
            Add(map, TriggerKind.Burning, debuffs.Burning);
            Add(map, TriggerKind.Shocked, debuffs.Shocked);
            Add(map, TriggerKind.Cursed, debuffs.WeakenedSlowed);
            files.Debuffs = map;
        }

        return files;
    }

    private static void Add(Dictionary<TriggerKind, IReadOnlyDictionary<string, int>> map, TriggerKind kind,
        Dictionary<string, int> entries)
    {
        if (entries != null && entries.Count > 0)
            map[kind] = entries;
    }

    private static T Read<T>(string path, Action<string> log) where T : class
    {
        try
        {
            if (!File.Exists(path))
            {
                log?.Invoke("FlaskHelper: missing data file " + path);
                return null;
            }

            return JsonConvert.DeserializeObject<T>(File.ReadAllText(path));
        }
        catch (Exception e)
        {
            log?.Invoke("FlaskHelper: cannot read " + path + ": " + e.Message);
            return null;
        }
    }

    private sealed class FlaskInfoFile
    {
        public Dictionary<string, FlaskActions> UniqueFlaskNames { get; set; }
        public Dictionary<string, FlaskActions> FlaskTypes { get; set; }
        public Dictionary<string, FlaskActions> FlaskMods { get; set; }
    }

    private sealed class BuffFile
    {
        [JsonProperty("flaskNameToBuffConversion")]
        public Dictionary<string, string> FlaskNameToBuffConversion { get; set; }

        [JsonProperty("flaskNameToBuffConversion2")]
        public Dictionary<string, string> FlaskNameToBuffConversion2 { get; set; }
    }

    private sealed class DebuffFile
    {
        public Dictionary<string, int> Bleeding { get; set; }
        public Dictionary<string, int> Corruption { get; set; }
        public Dictionary<string, int> Poisoned { get; set; }
        public Dictionary<string, int> Frozen { get; set; }
        public Dictionary<string, int> Chilled { get; set; }
        public Dictionary<string, int> Burning { get; set; }
        public Dictionary<string, int> Shocked { get; set; }
        public Dictionary<string, int> WeakenedSlowed { get; set; }
    }
}
