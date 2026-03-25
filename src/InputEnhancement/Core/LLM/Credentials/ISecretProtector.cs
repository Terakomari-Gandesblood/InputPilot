namespace InputEnhancement.Core.LLM.Credentials;

public interface ISecretProtector
{
    string Protect(string plainText);
    string Unprotect(string cipherText);
}