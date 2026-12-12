namespace MediaOrganizer.Core.Platforms;





public interface ICredentialCrypto
{
    string Encrypt(string plain);
    string Decrypt(string stored);
}
