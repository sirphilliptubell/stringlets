// MyCsv embeds Stringlet as internal types: this must not compile.
var hidden = new MyCsv.Internal.Stringlet("x");
System.Console.WriteLine(hidden.Length);
