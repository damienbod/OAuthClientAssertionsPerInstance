using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace Idp;

public class PublicKeyService
{
    private static readonly Dictionary<string, (string PublicKey, string Alg)> _inMemoryCache = [];

    public string CreateSession(string publicKey, string alg)
    {
        if (alg == "RS256")
        {
            using var key = RSA.Create();
            key.ImportFromPem(publicKey);
        }
        else if (alg == "ES256" || alg == "ES384")
        {
            using var key = ECDsa.Create();
            key.ImportFromPem(publicKey);
            var expectedCurve = alg == "ES256" ? ECCurve.NamedCurves.nistP256 : ECCurve.NamedCurves.nistP384;
            if (key.KeySize != (alg == "ES256" ? 256 : 384) ||
                key.ExportParameters(false).Curve.Oid.Value != expectedCurve.Oid.Value)
            {
                throw new ArgumentException("Public key size does not match algorithm", nameof(publicKey));
            }
        }
        else
        {
            throw new ArgumentException("Unsupported algorithm", nameof(alg));
        }

        var authSession = RandomNumberGenerator.GetHexString(32);

        // Add to cache with 10 min lifespan
        // DDoS protection required
        _inMemoryCache.Add(authSession, (publicKey, alg));

        return authSession;
    }

    /// <summary>
    /// Get public key from cache
    /// </summary>
    public string GetPublicKey(string authSession)
    {
        var data = _inMemoryCache.GetValueOrDefault(authSession);
        if (data.PublicKey != null)
        {
            return data.PublicKey;
        }

        throw new ArgumentNullException(nameof(authSession), "something went wrong");
    }

    /// <summary>
    /// Get public key from cache
    /// </summary>
    public SecurityKey GetPublicSecurityKey(string authSession, string alg)
    {
        var data = _inMemoryCache.GetValueOrDefault(authSession);
        if (data.PublicKey == null)
        {
            throw new ArgumentNullException(nameof(authSession), "something went wrong");
        }

        if (data.Alg != alg)
        {
            throw new ArgumentException("Assertion algorithm does not match registration", nameof(alg));
        }

        if (alg == "RS256")
        {
            return GetPublicSecurityKeyRS256(authSession);
        }
        else if (alg == "ES256" || alg == "ES384")
        {
            var keySize = alg == "ES256" ? 256 : 384;
            return GetPublicSecurityKeyECDSA(authSession, keySize);
        }

        throw new ArgumentException("Unsupported algorithm", nameof(alg));
    }

    private SecurityKey GetPublicSecurityKeyRS256(string authSession)
    {
        var publicKeyPem = _inMemoryCache.GetValueOrDefault(authSession);

        if (publicKeyPem.PublicKey != null)
        {
            RsaSecurityKey securityKey;
            var key = RSA.Create();
            key.ImportFromPem(publicKeyPem.PublicKey);
            securityKey = new RsaSecurityKey(key);

            return securityKey;
        }

        throw new ArgumentNullException(nameof(authSession), "something went wrong");
    }

    private SecurityKey GetPublicSecurityKeyECDSA(string authSession, int expectedKeySize)
    {
        var publicKeyPem = _inMemoryCache.GetValueOrDefault(authSession);

        if (publicKeyPem.PublicKey != null)
        {
            var key = ECDsa.Create();
            key.ImportFromPem(publicKeyPem.PublicKey);
            if (key.KeySize != expectedKeySize)
            {
                key.Dispose();
                throw new ArgumentException("Public key size does not match algorithm", nameof(authSession));
            }

            return new ECDsaSecurityKey(key);
        }

        throw new ArgumentNullException(nameof(authSession), "something went wrong");
    }
}
