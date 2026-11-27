using System.Runtime.InteropServices;
using System.Text;

namespace Revelei.Inference;

/// <summary>
/// PB106: the Hugging Face token a gated model's files need, such as FLUX.1 Fill [dev]'s, whose
/// license is accepted once on huggingface.co by the account the token belongs to. It is read from
/// HF_TOKEN, as Hugging Face's own tools read it, else from the Windows credential store, where
/// <see cref="Save"/> keeps it encrypted for this Windows user; it is never written to a file or a
/// log. It is sent to huggingface.co alone: the file itself comes from a redirect to a signed URL,
/// and HttpClient drops the Authorization header on a redirect to another host.
/// </summary>
public static class HuggingFaceToken
{
    /// <summary>The environment variable that overrides the stored token.</summary>
    public const string Variable = "HF_TOKEN";

    /// <summary>Where <see cref="Save"/> keeps it in the credential store.</summary>
    public const string Target = "Revelei/huggingface.co";

    /// <summary>The only host the token is sent to.</summary>
    public const string Host = "huggingface.co";

    private const uint Generic = 1;
    private const uint LocalMachine = 2;

    // Tests stand a token in here; it flows only through their own awaits.
    internal static readonly AsyncLocal<Func<string?>?> StandIn = new();

    /// <summary>The token: HF_TOKEN, else the stored one, else null.</summary>
    /// <returns>The token.</returns>
    public static string? Read() =>
        StandIn.Value is { } standIn ? standIn()
        : Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } variable ? variable
        : ReadStored(Target);

    /// <summary>Whether a request to this address carries the token.</summary>
    /// <param name="address">The file's URL.</param>
    /// <returns>True for huggingface.co over https.</returns>
    public static bool Applies(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return address.Scheme == Uri.UriSchemeHttps && string.Equals(address.Host, Host, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The model's page on huggingface.co, where its license is accepted, from a file's URL.</summary>
    /// <param name="address">A resolve URL, e.g. https://huggingface.co/owner/repo/resolve/commit/file.</param>
    /// <returns>https://huggingface.co/owner/repo, or the address itself when it names no repository.</returns>
    public static string PageOf(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        string[] parts = address.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? $"https://{Host}/{parts[0]}/{parts[1]}" : address.AbsoluteUri;
    }

    /// <summary>Keeps the token in the credential store for this Windows user.</summary>
    /// <param name="token">The token, as huggingface.co/settings/tokens shows it.</param>
    public static void Save(string token) => Write(Target, token);

    /// <summary>Removes the stored token; HF_TOKEN, if set, still applies.</summary>
    /// <returns>Whether one was stored.</returns>
    public static bool Forget() => Delete(Target);

    internal static string? ReadStored(string target)
    {
        if (!CredRead(target, Generic, 0, out IntPtr found))
        {
            return null;
        }

        try
        {
            Credential credential = Marshal.PtrToStructure<Credential>(found);
            return credential.CredentialBlobSize == 0 ? null : Marshal.PtrToStringUni(credential.CredentialBlob, (int)credential.CredentialBlobSize / 2);
        }
        finally
        {
            CredFree(found);
        }
    }

    internal static void Write(string target, string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        byte[] blob = Encoding.Unicode.GetBytes(token.Trim());
        IntPtr secret = Marshal.AllocHGlobal(blob.Length);
        try
        {
            Marshal.Copy(blob, 0, secret, blob.Length);
            Credential credential = new()
            {
                Type = Generic,
                TargetName = target,
                CredentialBlobSize = (uint)blob.Length,
                CredentialBlob = secret,
                Persist = LocalMachine,
                UserName = "token",
            };
            if (!CredWrite(ref credential, 0))
            {
                throw new IOException($"The token could not be kept in the Windows credential store (error {Marshal.GetLastPInvokeError()}).");
            }
        }
        finally
        {
            Marshal.Copy(new byte[blob.Length], 0, secret, blob.Length);
            Marshal.FreeHGlobal(secret);
        }
    }

    internal static bool Delete(string target) => CredDelete(target, Generic, 0);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string? UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredWrite(ref Credential credential, uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredDelete(string target, uint type, uint flags);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);
}

/// <summary>
/// PB106: huggingface.co refused a file because its model is gated, so the download stops at once,
/// never retried, and says where the license is accepted and how Revelei gets the token.
/// </summary>
/// <param name="page">The model's page on huggingface.co.</param>
/// <param name="hadToken">Whether a token was sent, so the refusal is of the token, not of its absence.</param>
public sealed class GatedModelException(string page, bool hadToken) : IOException(hadToken
    ? $"Hugging Face refused the token for {page}. Accept the license there while signed in with the account the token belongs to, or save a new token with revelei-cli models token."
    : $"{page} is gated. Accept its license there while signed in to Hugging Face, then give Revelei a read token: revelei-cli models token, or the {HuggingFaceToken.Variable} variable.")
{
    /// <summary>The model's page on huggingface.co.</summary>
    public string Page { get; } = page;

    /// <summary>Whether a token was sent.</summary>
    public bool HadToken { get; } = hadToken;
}
