using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace ParaDesk.Core
{
    // Release API hashes are mandatory. Once the installed app has an Authenticode
    // publisher, require the same signing key on its successor as well.
    internal static class UpdateSignature
    {
        private static X509Certificate Signer(string path)
        {
            try { return X509Certificate.CreateFromSignedFile(path); }
            catch (CryptographicException) { return null; }
        }

        internal static void Check(string current, string candidate)
        {
            using (var previous = Signer(current))
            using (var next = Signer(candidate))
            {
                if (previous == null && next == null) return;
                if (next == null || previous != null && (previous.GetKeyAlgorithm() != next.GetKeyAlgorithm() ||
                    previous.GetPublicKeyString() != next.GetPublicKeyString()))
                    throw new CryptographicException("Update publisher mismatch");

                var info = new FileInfo { Size = (uint)Marshal.SizeOf(typeof(FileInfo)), FilePath = candidate };
                var ptr = Marshal.AllocHGlobal((int)info.Size);
                try
                {
                    Marshal.StructureToPtr(info, ptr, false);
                    var data = new TrustData {
                        Size = (uint)Marshal.SizeOf(typeof(TrustData)), UIChoice = 2, // WTD_UI_NONE
                        UnionChoice = 1, File = ptr, // WTD_CHOICE_FILE
                        ProviderFlags = 0x80 // WTD_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT
                    };
                    var policy = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                    if (WinVerifyTrust(new IntPtr(-1), ref policy, ref data) != 0)
                        throw new CryptographicException("Untrusted update signature");
                }
                finally
                {
                    Marshal.DestroyStructure(ptr, typeof(FileInfo));
                    Marshal.FreeHGlobal(ptr);
                }
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileInfo
        {
            public uint Size;
            public string FilePath;
            public IntPtr Handle, KnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TrustData
        {
            public uint Size;
            public IntPtr PolicyCallback, SipClient;
            public uint UIChoice, RevocationChecks, UnionChoice;
            public IntPtr File;
            public uint StateAction;
            public IntPtr StateData, UrlReference;
            public uint ProviderFlags, UIContext;
            public IntPtr SignatureSettings;
        }

        [DllImport("wintrust.dll", ExactSpelling = true)]
        private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
    }
}
