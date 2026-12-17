#!/usr/bin/env bash
set -euo pipefail
umask 077
: "${BabelSdkDir:?Set BabelSdkDir to the absolute .NET 10 SDK folder}"
: "${BABEL_CLI:?Set BABEL_CLI to the absolute path of babel.dll}"
cd "$(dirname "$0")"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
BABEL_QUANTUM_SIGNING_PASSWORD=$(openssl rand -hex 32)
export BABEL_QUANTUM_SIGNING_PASSWORD
private="$work/issuer"
device="$work/device"
mkdir "$private" "$device"
cp Integrity.xml Encryption.xml "$private/"
dotnet build Issuer -c Release --artifacts-path "$work/artifacts" -o "$work/tools" -v:q
issuer() { dotnet "$work/tools/Issuer.dll" "$@"; }
issuer setup "$private"
dotnet build Client -c Release --artifacts-path "$work/artifacts" -o "$work/app" -p:TrustDir="$private" -v:q
mkdir "$work/protected"
cp -R "$work/app/." "$work/protected/"
app="$work/protected/Client.dll"
dotnet "$BABEL_CLI" "$work/app/Client.dll" --output "$app" \
    --quantum-integrity "$private/Integrity.xml" \
    --quantum-resource-encryption "$private/Encryption.xml" "$@"
client() { env -u BABEL_QUANTUM_SIGNING_PASSWORD dotnet "$app" "$@"; }
client export "$private"
client request "$device/device.seed" "$device/device.pub"
issuer issue "$private" "$device/device.pub" "$device/license.xml" "$device/file.bqe"
client read "$device/device.seed" "$device/license.xml" "$device/file.bqe" "$device/file.txt"
if [[ -n "${BABEL_QUANTUM_NATIVE:-}" ]]; then
    env -u BABEL_QUANTUM_SIGNING_PASSWORD python3 native_client.py "$BABEL_QUANTUM_NATIVE" "$private/licensing.pub" "$device"
fi
