"""Verify the .NET issuer's hybrid license and decrypt its file with the native SDK."""
import ctypes as c
import hashlib
from pathlib import Path
import sys


def check(status):
    if status != 0:
        raise RuntimeError(f"Babel native SDK returned {status}")


def run(library, trusted_key, device):
    sdk = c.CDLL(library)
    ptr = c.c_void_p
    text = c.c_char_p
    size = c.c_size_t
    sdk.babel_license_load.argtypes = [text, c.POINTER(ptr)]
    sdk.babel_license_verify.argtypes = [ptr, text, text]
    sdk.babel_license_validate.argtypes = [ptr]
    sdk.babel_license_feature_enabled.argtypes = [ptr, text]
    sdk.babel_license_free.argtypes = [ptr]
    sdk.babel_license_free.restype = None
    sdk.babel_quantum_decrypt_file.argtypes = [ptr, size, text, text]

    license_handle = ptr()
    check(sdk.babel_license_load((device / "license.xml").read_bytes(), c.byref(license_handle)))
    try:
        # The trusted key comes from provisioning, never from the license.
        check(sdk.babel_license_verify(license_handle, b"ML-DSA-65+RSA-PSS-3072", trusted_key.read_bytes()))
        check(sdk.babel_license_validate(license_handle))
        sealed = device / "file.bqe"
        digest = hashlib.sha256(sealed.read_bytes()).hexdigest().upper()
        if sdk.babel_license_feature_enabled(license_handle, ("Message_" + digest).encode()) != 1:
            raise PermissionError("File not granted by this license")
        seed = (device / "device.seed").read_bytes()
        output = device / "native.txt"
        check(sdk.babel_quantum_decrypt_file(seed, len(seed), str(sealed).encode(), str(output).encode()))
        if output.read_bytes() != b"File for this device":
            raise ValueError("Unexpected content")
        print("Native SDK verified hybrid license and decrypted the .NET file")
    finally:
        sdk.babel_license_free(license_handle)


if __name__ == "__main__":
    run(sys.argv[1], Path(sys.argv[2]), Path(sys.argv[3]))
