// The app uses the public Stringlets package while MyCsv uses its own embedded copy.
Stringlet greeting = "hello world";
System.Console.WriteLine(greeting.Substring(6).ToString() + "|" + string.Join("|", MyCsv.CsvParser.ParseLine("x, y")));
