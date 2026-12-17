using Babel.Licensing;
using Babel.Licensing.Quantum;

// Run only on a trusted, isolated demo issuer with an empty private work directory.
string path = args[1];
string FileAt(string name) => Path.Combine(path, name);
char[] password = Environment.GetEnvironmentVariable("BABEL_QUANTUM_SIGNING_PASSWORD")!.ToCharArray();
if (args[0] == "setup")
{
    Directory.CreateDirectory(path);
    void Generate(string name, string algorithm)
    {
        var key = PostQuantumSignature.Generate(algorithm);
        using var pem = File.Open(FileAt(name + ".pem"), FileMode.CreateNew);
        key.WritePem(pem, false, password);
        File.WriteAllText(FileAt(name + ".pub"), key.PublicKey);
    }
    Generate("publisher", MLDsaSignature.Algorithm);
    Generate("licensing", HybridSignature.Algorithm);
    byte[] escrow = QuantumEncryption.GeneratePrivateKey();
    File.WriteAllBytes(FileAt("escrow.seed"), escrow);
    File.WriteAllBytes(FileAt("escrow.pub"), QuantumEncryption.GetPublicKey(escrow));
    return;
}

if (args[0] != "issue") throw new ArgumentException("Expected setup or issue.");
// Only import the index exported by the trusted build, never load a customer assembly.
var publisher = MLDsaSignature.FromPublicKey(File.ReadAllText(FileAt("publisher.pub")));
var group = QuantumResourceCatalog.Open(name => File.OpenRead(FileAt(name)), "Maps", publisher, encrypted: true);
var issuer = PostQuantumSignature.ReadPem(File.ReadAllBytes(FileAt("licensing.pem")), password);
var license = new XmlLicense().ForAssembly("Client");
license.Id = "DemoMaps";
license.ExpireDate = DateTime.UtcNow.AddDays(1);
// The demo operator has approved this one local request. In production authenticate
// the account and device, verify possession and check product and group entitlements.
byte[] recipient = File.ReadAllBytes(args[2]);
group.AddGrant(license, File.ReadAllBytes(FileAt("escrow.seed")), recipient);
// Anyone with the device public key can seal a file. Bind these exact ciphertext
// bytes to the signed license so the recipient can authenticate the sender.
File.WriteAllText(FileAt("message.txt"), "File for this device");
QuantumEncryption.EncryptFile(recipient, FileAt("message.txt"), args[4]);
byte[] digest = System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(args[4]));
license.Features.Add(new Feature("Message_" + Convert.ToHexString(digest)));
var builder = new XmlLicenseBuilder(issuer);
builder.AddOrUpdate(license);
builder.Sign();
File.WriteAllText(args[3], builder.ToXml());
