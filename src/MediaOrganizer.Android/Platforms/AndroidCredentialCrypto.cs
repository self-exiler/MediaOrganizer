using System.Text;
using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using MediaOrganizer.Core.Platforms;
using MediaOrganizer.Core.Security;

namespace MediaOrganizer.Android.Platforms;





public sealed class AndroidCredentialCrypto : ICredentialCrypto
{
    private const string KeyAlias = "mediaorganizer_master";
    private const string Transformation = "AES/GCM/NoPadding";
    private const int GcmIvLength = 12;

    public string Encrypt(string plain)
    {
        try
        {
            var cipher = Cipher.GetInstance(Transformation)!;
            cipher.Init(CipherMode.EncryptMode, GetOrCreateKey());
            var cipherText = cipher.DoFinal(Encoding.UTF8.GetBytes(plain));
            var iv = cipher.GetIV();
            if (cipherText is null || iv?.Length != GcmIvLength)
                throw new System.Security.Cryptography.CryptographicException("Keystore 未返回有效密文或 IV");
            var buf = new byte[iv.Length + cipherText.Length];
            Buffer.BlockCopy(iv, 0, buf, 0, iv.Length);
            Buffer.BlockCopy(cipherText, 0, buf, iv.Length, cipherText.Length);
            return CredentialCrypto.KeystorePrefix + Convert.ToBase64String(buf);
        }
        catch (Exception ex)
        {
            
            
            throw new System.Security.Cryptography.CryptographicException("Keystore 加密失败，无法安全存储凭据", ex);
        }
    }

    public string Decrypt(string stored)
    {
        if (!stored.StartsWith(CredentialCrypto.KeystorePrefix, StringComparison.Ordinal))
            throw new System.Security.Cryptography.CryptographicException("此密码属于其他平台，请重新输入");

        try
        {
            var buf = Convert.FromBase64String(stored[CredentialCrypto.KeystorePrefix.Length..]);
            var spec = new GCMParameterSpec(128, buf, 0, GcmIvLength);
            var cipher = Cipher.GetInstance(Transformation)!;
            cipher.Init(CipherMode.DecryptMode, GetOrCreateKey(), spec);
            var plain = cipher.DoFinal(buf, GcmIvLength, buf.Length - GcmIvLength)
                ?? throw new System.Security.Cryptography.CryptographicException("Keystore 未返回明文");
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex)
        {
            throw new System.Security.Cryptography.CryptographicException("无法解密已保存的密码，请重新输入", ex);
        }
    }

    private static IKey GetOrCreateKey()
    {
        var keyStore = KeyStore.GetInstance("AndroidKeyStore")!;
        keyStore.Load(null);
        if (keyStore.GetKey(KeyAlias, null) is IKey existing)
            return existing;

        var generator = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, "AndroidKeyStore")!;
        var spec = new KeyGenParameterSpec.Builder(KeyAlias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetBlockModes(KeyProperties.BlockModeGcm)
            .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)
            .SetKeySize(256)
            .Build();
        generator.Init(spec);
        return generator.GenerateKey()!;
    }
}
