using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace DeadSix
{
    // Only the public key ships. The signing key lives in the owner's Windows user
    // key store. Opening the game on a friend's PC never creates or imports a key.
    internal static class ClubIdentity
    {
        const string Modulus = "tG47ZzByz2qAt+rz5MxQEmD0//PPOiYnw3IepL2ONlsCx8Qepr7h5s1xsGhI4zy0CkLYpc7ofnkse86ckw+OURo/B3qTh9H18ktY3pg/XuTiDXznvSGaUMHMkzHTer84jfMS6yghpS8R2kmRR+4qtbLFTF27lHU4sCCeSS5RUZy/quz5rXav5mcul8K9hcwwIYXdxw/pEahjaoExHwfteSvJrcyRvVEXCpbladPv8nUKSQEBBjG/5rswlxZL67AzRca64NP55pWejd4QsaFK2eZrYAfDZ+3BlWC9Wc7Z0J1p3ds24UKi0T4NNXQz8dxU0r031kuHW6XghlPYWB3/VQ==";
        const string KeyName = "DeadSix.Redline.Club.v1";

        static byte[] Ticket(string room, int id)
        {
            using var sha = SHA256.Create();
            return sha.ComputeHash(Encoding.ASCII.GetBytes("DeadSix/Redline/Club/v1/" + room + "/" + id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        internal static bool Verify(string room, int id, string signature)
        {
            if (string.IsNullOrEmpty(room) || id < 1 || signature == null || signature.Length != 344) return false;
            try
            {
                using var rsa = RSA.Create();
                rsa.ImportParameters(new RSAParameters {
                    Modulus = Convert.FromBase64String(Modulus),
                    Exponent = new byte[] { 1, 0, 1 }
                });
                return rsa.VerifyHash(Ticket(room, id), Convert.FromBase64String(signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
            catch (FormatException) { return false; }
            catch (CryptographicException) { return false; }
        }

#if DS_STUDIO_CHECK
        internal static bool WithoutKey;
#endif
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("ncrypt.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int NCryptOpenStorageProvider(out IntPtr provider, string name, int flags);
        [DllImport("ncrypt.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int NCryptOpenKey(IntPtr provider, out IntPtr key, string name, int legacy, int flags);
        [DllImport("ncrypt.dll", ExactSpelling = true)]
        static extern int NCryptSignHash(IntPtr key, ref IntPtr paddingInfo, byte[] hash, int length, [Out] byte[] signature, int size, out int written, int flags);
        [DllImport("ncrypt.dll", ExactSpelling = true)]
        static extern int NCryptFreeObject(IntPtr handle);
#endif

        internal static string Sign(string room, int id)
        {
#if DS_STUDIO_CHECK
            if (WithoutKey) return "";
#endif
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            const int silent = 0x40, pkcs1 = 2;
            IntPtr key = IntPtr.Zero, alg = IntPtr.Zero, store = IntPtr.Zero;
            try
            {
                if (NCryptOpenStorageProvider(out store, "Microsoft Software Key Storage Provider", 0) != 0 ||
                    NCryptOpenKey(store, out key, KeyName, 0, silent) != 0) return "";
                alg = Marshal.StringToHGlobalUni("SHA256");
                var hash = Ticket(room, id);
                var signature = new byte[256];
                if (NCryptSignHash(key, ref alg, hash, hash.Length, signature, signature.Length, out int n, pkcs1 | silent) == 0 && n == signature.Length)
                {
                    var proof = Convert.ToBase64String(signature);
                    if (Verify(room, id, proof)) return proof;
                }
            }
            finally
            {
                if (alg != IntPtr.Zero) Marshal.FreeHGlobal(alg);
                if (key != IntPtr.Zero) NCryptFreeObject(key);
                if (store != IntPtr.Zero) NCryptFreeObject(store);
            }
#endif
            return "";
        }
    }
}
