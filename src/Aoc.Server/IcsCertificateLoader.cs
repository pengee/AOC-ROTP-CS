using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography;
using System.Net;

namespace Aoc.Server
{
    /// <summary>
    /// Loads or creates the TLS certificate for the ICS gRPC endpoint (port 5001).
    /// Prefers configured cert files (PEM, CRT+KEY) and falls back to a self-signed
    /// cert with CN=localhost and SAN entries for localhost + all global domains.
    /// </summary>
    public static class IcsCertificateLoader
    {
        /// <summary>
        /// Loads a TLS certificate from configured paths, or creates a self-signed fallback.
        /// Checks IcsCertPemPath, then IcsCertPath+IcsCertKeyPath, then falls back to self-signed.
        /// </summary>
        /// <param name="config">The IConfiguration source for IcsCertPemPath, IcsCertPath, and IcsCertKeyPath.</param>
        /// <returns>An X509Certificate2 ready for Kestrel TLS — either a loaded cert or a self-signed one re-imported as PFX.</returns>
        public static X509Certificate2 LoadOrCreate(IConfiguration config)
        {
            // Certs live in <project>/certs (copied to the output dir by the .csproj and gitignored).
            string certsDir = Path.Combine(AppContext.BaseDirectory, "certs");
        
            // Check PEM-only path first, then CRT+KEY pair, with config overrides.
            string pem = config["IcsCertPemPath"] ?? Path.Combine(certsDir, "server.pem");
            string cert = config["IcsCertPath"] ?? Path.Combine(certsDir, "server.crt");
            string key = config["IcsCertKeyPath"] ?? Path.Combine(certsDir, "server.key");

            try
            {
                // Try loading from PEM file (single file with cert + key).
                if (File.Exists(pem) && new FileInfo(pem).Length > 0)
                {
                    return PersistForSChannel(X509Certificate2.CreateFromPemFile(pem));
                }
            
                // Try loading from separate CRT + KEY files.
                if (File.Exists(cert) && File.Exists(key) && new FileInfo(cert).Length > 0)
                {
                    return PersistForSChannel(X509Certificate2.CreateFromPemFile(cert, key));
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[CertLoader] Could not load configured ICS cert ({ex.Message}); using self-signed fallback.");
            }

            Console.Error.WriteLine("[CertLoader] Using self-signed ICS cert (CN=localhost, O=AoC-Emu) — mirrors AOC-ROTP generate_self_signed_cert.");
            return CreateSelfSigned();
        }

        /// <summary>
        /// Creates a self-signed X509 certificate with CN=localhost, O=AoC-Emu, SHA256 signature,
        /// and SAN entries for localhost (IP + DNS) plus all global Ashes of Creation domains.
        /// Valid from yesterday to today + 365 days to avoid clock-skew rejection.
        /// </summary>
        /// <returns>A self-signed X509Certificate2 ready for Kestrel TLS.</returns>
        private static X509Certificate2 CreateSelfSigned()
        {
            using RSA rsa = RSA.Create(2048);
            CertificateRequest req = new CertificateRequest("CN=localhost, O=AoC-Emu", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

            // Basic constraints: not a CA certificate.
            req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));

            // Key usage: digital signature + key encipherment.
            req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));

            // Enhanced key usage: server authentication (TLS server).
            req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1", "serverAuth")], false));

            // Subject Alternative Names: localhost (DNS + IP) plus all global AOC domains.
            SubjectAlternativeNameBuilder alternativeNameBuilder = new SubjectAlternativeNameBuilder();
            alternativeNameBuilder.AddDnsName("localhost");
            alternativeNameBuilder.AddIpAddress(IPAddress.Loopback);
            alternativeNameBuilder.AddDnsName("prod-global.ashesofcreation.com");
            alternativeNameBuilder.AddDnsName("release-global.ashesofcreation.com");
            alternativeNameBuilder.AddDnsName("stage-global.ashesofcreation.com");
            req.CertificateExtensions.Add(alternativeNameBuilder.Build());

            // Valid from yesterday to avoid clock-skew rejection; 1-year life.
            X509Certificate2 cert = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(365));

            // Re-import from a PFX so s-channel (Kestrel on Windows) can access the private key.
            return PersistForSChannel(cert);
        }

        /// <summary>
        /// Re-exports an X509Certificate2 as a PFX (password-protected) and reloads it with
        /// Exportable + PersistKeySet flags so s-channel (Kestrel on Windows) can use the private key
        /// for the TLS handshake. A cert loaded directly from PEM keeps its key ephemeral, which
        /// s-channel cannot consume — the handshake then fails server-side.
        /// </summary>
        /// <param name="source">The source certificate to re-export and reload as PFX.</param>
        /// <returns>A re-imported X509Certificate2 with a persisted key set for s-channel.</returns>
        private static X509Certificate2 PersistForSChannel(X509Certificate2 source)
        {
            const string pwd = "aoc-emu";
            byte[] pfx = source.Export(X509ContentType.Pfx, pwd);
            source.Dispose();
            return X509CertificateLoader.LoadPkcs12(pfx, pwd, X509KeyStorageFlags.Exportable | X509KeyStorageFlags.PersistKeySet);
        }
    }
}
