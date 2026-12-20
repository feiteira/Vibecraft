using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Vibecraft.Net.Identity;

/// <summary>
/// A persistent self-signed ECDSA P-256 identity used for mutual TLS peer
/// authentication. The certificate is generated locally and stored as PEM; no
/// certificate authority or account system is required.
/// </summary>
public sealed class DeviceIdentity : IDisposable
{
    private DeviceIdentity(X509Certificate2 certificate, string keyPem)
    {
        Certificate = certificate;
        DeviceId = ComputeDeviceId(certificate);
        CertPem = certificate.ExportCertificatePem();
        KeyPem = keyPem;
    }

    public string DeviceId { get; }

    public X509Certificate2 Certificate { get; }

    public string CertPem { get; }

    public string KeyPem { get; }

    public string ShortId => Identity.DeviceId.ShortId(DeviceId);

    public static DeviceIdentity CreateEphemeral()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        // Capture the key while owned by the exportable ECDsa instance. On
        // Windows, a key retrieved back from X509Certificate2 may reject
        // PKCS#8 export even though the certificate itself is usable.
        var keyPem = ecdsa.ExportPkcs8PrivateKeyPem();
        var request = new CertificateRequest(
            $"CN=vibecraft-{Guid.NewGuid():N}",
            ecdsa,
            HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(
            new X509BasicConstraintsExtension(false, false, 0, false));
        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(
                X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment,
                false));
        request.CertificateExtensions.Add(
            new X509SubjectKeyIdentifierExtension(request.PublicKey, false));

        var now = DateTimeOffset.UtcNow;
        using var selfSigned = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(20));
        return new DeviceIdentity(Normalize(selfSigned), keyPem);
    }

    public static DeviceIdentity LoadOrCreate(string directoryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        var certPath = Path.Combine(directoryPath, "device-cert.pem");
        var keyPath = Path.Combine(directoryPath, "device-key.pem");
        if (File.Exists(certPath) && File.Exists(keyPath))
        {
            try
            {
                return Load(certPath, keyPath);
            }
            catch (Exception)
            {
                // Corrupt or incompatible identity files fall back to a fresh identity.
            }
        }

        var identity = CreateEphemeral();
        identity.Save(directoryPath);
        return identity;
    }

    public static DeviceIdentity Load(string certPath, string keyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(certPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyPath);
        var certPem = File.ReadAllText(certPath);
        var keyPem = File.ReadAllText(keyPath);
        using var loaded = X509Certificate2.CreateFromPem(certPem, keyPem);
        return new DeviceIdentity(Normalize(loaded), keyPem);
    }

    public void Save(string directoryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        Directory.CreateDirectory(directoryPath);
        var certPath = Path.Combine(directoryPath, "device-cert.pem");
        var keyPath = Path.Combine(directoryPath, "device-key.pem");
        File.WriteAllText(certPath, CertPem);
        File.WriteAllText(keyPath, KeyPem);
        TryRestrictPermissions(keyPath);
    }

    public static string ComputeDeviceId(X509Certificate2 certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        return Identity.DeviceId.FromCertificateDer(certificate.RawData);
    }

    /// <summary>
    /// Round-trips a certificate through PFX so it can be used with
    /// <see cref="System.Net.Security.SslStream"/> identically on every platform.
    /// </summary>
    private static X509Certificate2 Normalize(X509Certificate2 certificate)
    {
        var pfx = certificate.Export(X509ContentType.Pfx);
        return new X509Certificate2(pfx, (string?)null, X509KeyStorageFlags.Exportable);
    }

    private static void TryRestrictPermissions(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            var mode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            File.SetUnixFileMode(path, mode);
        }
        catch
        {
            // Permission tightening is best-effort.
        }
    }

    public void Dispose() => Certificate.Dispose();
}
