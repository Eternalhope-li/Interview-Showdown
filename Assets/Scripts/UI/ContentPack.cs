using System;
using System.Security.Cryptography;
using System.Text;

namespace InterviewSimulator.UI
{
    // Offline packaging protects data at rest. The player must also be able to read it.
    public static partial class ContentPack
    {
        const int IvSize = 16, TagSize = 32;
        static partial void LoadKeys(ref byte[] keys);

        static byte[] Key(int offset)
        {
            byte[] keys = null;
            LoadKeys(ref keys);
            if (keys == null || keys.Length != 64)
                throw new InvalidOperationException("Run Tools/prepare_content_key.ps1 before building.");
            var key = new byte[32];
            Buffer.BlockCopy(keys, offset, key, 0, key.Length);
            Array.Clear(keys, 0, keys.Length);
            return key;
        }

        static Aes Cipher()
        {
            var aes = Aes.Create();
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = Key(0);
            return aes;
        }

#if UNITY_EDITOR
        public static byte[] Seal(string json)
        {
            using (var aes = Cipher())
            using (var mac = new HMACSHA256(Key(32)))
            {
                aes.GenerateIV();
                var data = Encoding.UTF8.GetBytes(json);
                using (var enc = aes.CreateEncryptor())
                {
                    var encrypted = enc.TransformFinalBlock(data, 0, data.Length);
                    var pack = new byte[IvSize + encrypted.Length + TagSize];
                    aes.IV.CopyTo(pack, 0);
                    encrypted.CopyTo(pack, IvSize);
                    int end = pack.Length - TagSize;
                    mac.ComputeHash(pack, 0, end).CopyTo(pack, end);
                    return pack;
                }
            }
        }
#endif

        public static string Open(byte[] pack)
        {
            if (pack == null || pack.Length < IvSize * 2 + TagSize || pack.Length % IvSize != 0)
                throw new CryptographicException("Invalid interview content.");
            int end = pack.Length - TagSize;
            using (var mac = new HMACSHA256(Key(32)))
            {
                var expected = mac.ComputeHash(pack, 0, end);
                if (!CryptographicOperations.FixedTimeEquals(expected, new ArraySegment<byte>(pack, end, TagSize)))
                    throw new CryptographicException("Interview content failed authentication.");
            }
            using (var aes = Cipher())
            {
                var iv = new byte[IvSize];
                Buffer.BlockCopy(pack, 0, iv, 0, IvSize);
                aes.IV = iv;
                using (var dec = aes.CreateDecryptor())
                    return Encoding.UTF8.GetString(dec.TransformFinalBlock(pack, IvSize, end - IvSize));
            }
        }
    }
}
