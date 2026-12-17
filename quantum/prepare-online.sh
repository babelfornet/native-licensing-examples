#!/usr/bin/env bash
# Create a disposable demo environment outside the source tree. Never publish its contents.
set -euo pipefail
umask 077
: "${BabelSdkDir:?Set BabelSdkDir to the .NET 10 SDK directory}"
: "${BABEL_CLI:?Set BABEL_CLI to the full path of babel.dll}"
: "${BABEL_QUANTUM_SIGNING_PASSWORD:?Set a unique disposable demo password}"
work=${1:?Pass a new absolute directory outside the checkout}
[[ "$work" = /* && ! -e "$work" ]] || { echo "Choose a new absolute path." >&2; exit 1; }
mkdir "$work"
cd "$(dirname "$0")"
private="$work/issuer"
mkdir "$private" "$work/device" "$work/client"
cp Integrity.xml Encryption.xml "$private/"
dotnet build Issuer -c Release --artifacts-path "$work/artifacts" -o "$work/tools" -v:q
dotnet "$work/tools/Issuer.dll" setup "$private"
dotnet build Client -c Release --artifacts-path "$work/artifacts" -o "$work/app" -p:TrustDir="$private" -v:q
cp -R "$work/app/." "$work/client/"
app="$work/client/Client.dll"
dotnet "$BABEL_CLI" "$work/app/Client.dll" --output "$app" \
    --quantum-integrity "$private/Integrity.xml" \
    --quantum-resource-encryption "$private/Encryption.xml"
unset BABEL_QUANTUM_SIGNING_PASSWORD
dotnet "$app" export "$private"
dotnet "$app" request "$work/device/device.seed" "$work/device/device.pub"
echo "Demo ready. Configure the test service as described in README.md before activation."
