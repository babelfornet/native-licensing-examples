# Quantum licensing for application data

**Development preview for Babel 12.4.2 Insider and .NET 10.** These sources require a matching build with Quantum Resource support. The 12.2.0 packages in this repository and 12.4.1 do not expose these APIs. No SDK, activation credentials, private keys or license files are included. [Read the guide](https://docs.babelfor.net/obfuscator/quantum-resources).

Choose the offline walkthrough for a local test without a service. The [online client](Client/OnlineClient.cs) additionally needs a test instance of Babel Licensing Service with automatic resource grants enabled.

## Run offline

Install the .NET 10 SDK, OpenSSL and a Babel build that offers both quantum options. Configure a valid Babel build license in the usual way. Use absolute paths to the installed CLI and the **distributed** managed SDK.

```bash
export BabelSdkDir=/path/to/sdk/net10.0
export BABEL_CLI=/path/to/cli/babel.dll
# Optional Python 3 client using the native SDK for your OS and architecture
export BABEL_QUANTUM_NATIVE=/path/to/libBabelLicensingNative.dylib
./run.sh
./run.sh --resourceencryption
```

The script uses Bash on macOS and Linux. It builds in a temporary directory, copies only public trust anchors into the client and deletes the workspace on exit. Expected output includes `Signed offline notice`, `Private licensed map data` and `File for this device`. With the optional native library it also prints `Native SDK verified hybrid license and decrypted the .NET file`.

## Follow the exchange

1. [Issuer setup](Issuer/Program.cs) creates separate publisher and license signing keys and an ML-KEM key for the issuer. The build receives the publisher's encrypted PEM and the issuer's public encryption key. The application pins both signature verification keys.
2. [Integrity.xml](Integrity.xml) selects a public notice. [Encryption.xml](Encryption.xml) selects private map data. Both use exact manifest names. The unselected file remains available through the normal application API, including when classic resource encryption is enabled.
3. [Client](Client/Program.cs) verifies the notice offline. The trusted build exports the signed Maps index. The device generates a private seed, then sends only its public key for enrollment.
4. The issuer grants the group to that device in a one-day XML license. It also encrypts a file with `QuantumEncryption.EncryptFile` and includes its digest as a signed feature. The hybrid profile requires ML-DSA-65 and RSA-PSS-3072.
5. The .NET client validates the XML before reading a licensed resource. Both .NET and [Python via the native ABI](native_client.py) check the signed file digest before decrypting the same file. The native sample covers licensing and BQE1 file encryption. Reading the assembly catalog uses the managed SDK.

## Activate online

Use an isolated test service. This sample creates a real activation on that service and releases the seat in a finally block. Use a disposable test license. If the process is interrupted or deactivation fails, confirm that the seat was released.

1. Set the same SDK and CLI paths as above. Set `BABEL_QUANTUM_SIGNING_PASSWORD` through your secret manager to a unique disposable password. Choose a new private directory outside the checkout.

   ```bash
   export DEMO="$HOME/quantum-maps-demo"
   ./prepare-online.sh "$DEMO"
   ```

2. On the test service, import the encrypted hybrid signing key from `issuer/licensing.pem`. For this disposable example the service key password `BABEL_LICENSING_PQ_KEY_PASSWORD` must match the one used for setup. Create an activation template using that key and issue a test license for the Client assembly with the feature `LicensedMaps`. Record the template's numeric ID.
3. Securely provision the three files named below from the trusted demo issuer directory. Keep `escrow.seed` readable only by the service account. The application receives neither that seed nor the signing keys. Merge this JSON under the existing `Licensing` section of the test service settings. Replace 123 and the paths, then restart the test instance.

   ```json
   {
     "QuantumResourceGroups": [
       {
         "TemplateId": 123,
         "Feature": "LicensedMaps",
         "Group": "Maps",
         "IndexFile": "/srv/maps/Babel.Quantum.v1.Maps.index",
         "PublisherAlgorithm": "ML-DSA-65",
         "PublisherPublicKeyFile": "/srv/maps/publisher.pub",
         "IssuerSeedFile": "/run/secrets/escrow.seed"
       }
     ]
   }
   ```

4. Use HTTPS and set `BABEL_LICENSING_URL` to the test service root. Supply `BABEL_USER_KEY` securely. Run the client from a separate shell without issuer credentials.

   ```bash
   dotnet "$DEMO/client/Client.dll" online "$DEMO/device/device.seed"
   ```

Expect `Opened the licensed map after online activation.` The SDK proves possession of the device key, receives a grant inside the signed activation license, opens the map, refreshes the license, then deactivates. Each pending challenge lasts two minutes. Route both activation requests to one instance and persist the service Data Protection key ring. Reusing an active seat requires the enrolled device key. Deactivate before replacing that key.

To test a denial, remove the feature on the test license and repeat. Restore the feature before further tests. Clean up the test license, template, keys and private demo directory when done. A new build needs its own trusted index. No service is contacted by the offline script.

## Before using this pattern in a product

Use independent key stores and credentials for the build, issuer and device. Keep the trusted build index and issuer keys away from clients. Pin the public keys through trusted provisioning. Authenticate and authorize each enrollment, verify device key possession and confirm the group purchase before calling `AddGrant`. The offline demo approves a single synthetic request locally. Its seed files, shared demo password and local process separation are for testing only.

Keep the ciphertext in private storage from verification through file decryption. For shared or mutable sources, stage a private copy first. Use a protected platform key store for the device seed. Never send or log that seed. An offline license cannot retract data already read. Rebuilds generate a new index and group key, so issue new grants for new builds.
