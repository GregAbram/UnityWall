// Settings from the command line and an optional svis.json, from ABR_Assets.
//
// Command line: `-key value` pairs. A key with no value (the next argument is
// another key, or there is none) is stored as "true"; a negative number is a
// value, not a key. svis.json, in the config folder, adds string settings;
// the command line wins over it.
//
// The config folder: -ABRConfig, else $ABRConfig, else the home folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace TACC.Wall
{
    public class Configurator
    {
        private static Configurator instance;
        public static Configurator Instance => instance ??= new Configurator();

        private readonly Dictionary<string, string> cfg = new Dictionary<string, string>();

        private Configurator()
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 1; i < args.Length; i++)
            {
                var a = args[i];
                if (a.Length < 2 || a[0] != '-')
                {
                    continue;
                }
                bool hasValue = i + 1 < args.Length &&
                    (!args[i + 1].StartsWith("-") || double.TryParse(args[i + 1], out _));
                if (hasValue)
                {
                    cfg[a] = args[i + 1];
                    i++;
                }
                else
                {
                    cfg[a] = "true";
                }
            }

            var file = Path.Combine(ConfigDirectory(), "svis.json");
            if (File.Exists(file))
            {
                try
                {
                    var settings = JObject.Parse(File.ReadAllText(file)).ToObject<Dictionary<string, string>>();
                    foreach (var key in settings.Keys)
                    {
                        if (!cfg.ContainsKey(key))
                        {
                            cfg[key] = settings[key];
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Wall] can't read {file}: {e.Message}");
                }
            }
        }

        public string ConfigDirectory()
        {
            if (cfg.TryGetValue("-ABRConfig", out var dir))
            {
                return dir;
            }
            return Environment.GetEnvironmentVariable("ABRConfig")
                ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        public bool GetString(string key, out string value)
        {
            if (cfg.TryGetValue(key, out value))
            {
                return true;
            }
            value = "none";
            return false;
        }

        public bool Has(string key) => cfg.ContainsKey(key);

        public void Log(string msg) => Debug.Log("[Wall] " + msg.TrimEnd());

        public List<string> Keys() => cfg.Keys.ToList();
    }
}
