using System.Security.Cryptography;
using System.Text;

namespace CcAvenueSample.Api;

/// <summary>
/// CCAvenue uses AES-128-CBC. Key = MD5(workingKey) (16 bytes), IV = bytes 0..15, PKCS7 padding.
/// Cipher text is exchanged as a hex string.
/// </summary>
public static class CcAvenueCrypto
{
    private static readonly byte[] Iv =
        { 0x00,0x01,0x02,0x03,0x04,0x05,0x06,0x07,0x08,0x09,0x0a,0x0b,0x0c,0x0d,0x0e,0x0f };

    private static byte[] DeriveKey(string workingKey) =>
        MD5.HashData(Encoding.UTF8.GetBytes(workingKey));

    public static string Encrypt(string plainText, string workingKey)
    {
        using var aes = Aes.Create();
        aes.Key = DeriveKey(workingKey);
        var cipher = aes.EncryptCbc(Encoding.UTF8.GetBytes(plainText), Iv, PaddingMode.PKCS7);
        return Convert.ToHexString(cipher).ToLowerInvariant();
    }

    public static string Decrypt(string hexCipher, string workingKey)
    {
        using var aes = Aes.Create();
        aes.Key = DeriveKey(workingKey);
        var plain = aes.DecryptCbc(Convert.FromHexString(hexCipher), Iv, PaddingMode.PKCS7);
        return Encoding.UTF8.GetString(plain);
    }
}
