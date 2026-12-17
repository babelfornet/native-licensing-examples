using Babel.Licensing.Quantum;
using System.Reflection;

var app = Assembly.GetExecutingAssembly();
string Text(Stream stream)
{
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd().Trim();
}
void Check(string actual, string expected)
{
    if (actual != expected) throw new InvalidDataException("Unexpected application data.");
    Console.WriteLine(actual);
}

Check(Text(app.GetManifestResourceStream("legacy.txt")!), "Unselected application data");
var publisher = MLDsaSignature.FromPublicKey(Text(app.GetManifestResourceStream("publisher.pub")!));
var notices = QuantumResourceCatalog.Open(app, "Notices", publisher, encrypted: false);
Check(Text(notices.OpenRead("notice.txt")), "Signed offline notice");
var maps = QuantumResourceCatalog.Open(app, "Maps", publisher, encrypted: true);
switch (args[0])
{
    case "export":
        // Trusted build step for the offline issuer.
        string index = QuantumResourceCatalog.IndexName("Maps");
        using (var input = app.GetManifestResourceStream(index)!)
        using (var output = File.Create(Path.Combine(args[1], index)))
            input.CopyTo(output);
        break;
    case "online":
        await OnlineClient.Run(maps, Text(app.GetManifestResourceStream("licensing.pub")!), args[1]);
        break;
    case "request":
        // Temporary private demo workspace only. Use protected device storage in an app.
        byte[] key = QuantumEncryption.GeneratePrivateKey();
        using (var seedFile = File.Open(args[1], FileMode.CreateNew)) seedFile.Write(key);
        File.WriteAllBytes(args[2], QuantumEncryption.GetPublicKey(key));
        break;
    case "read":
        var issuer = HybridSignature.FromPublicKey(Text(app.GetManifestResourceStream("licensing.pub")!));
        byte[] seed = File.ReadAllBytes(args[1]);
        string xml = File.ReadAllText(args[2]);
        Check(Text(maps.OpenRead("map.txt", xml, issuer, seed, typeof(Program))), "Private licensed map data");
        var license = issuer.CreateXmlManager().Validate(xml, typeof(Program));
        byte[] digest = System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(args[3]));
        if (!license.Features.Any(f => f.Name == "Message_" + Convert.ToHexString(digest)))
            throw new UnauthorizedAccessException("File not granted by this license.");
        QuantumEncryption.DecryptFile(seed, args[3], args[4]);
        Check(File.ReadAllText(args[4]), "File for this device");
        break;
    default:
        throw new ArgumentException("Expected export, request, online or read.");
}
