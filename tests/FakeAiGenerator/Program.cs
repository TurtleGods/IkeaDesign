using System;
using System.IO;

if (args.Length < 4 || args[0] != "object" || args[2] != "-o") return 2;
var source = Environment.GetEnvironmentVariable("HOMEFORM_TEST_GLB");
if (string.IsNullOrWhiteSpace(source) || !File.Exists(source)) return 3;
File.Copy(source, args[3], true);
return 0;
