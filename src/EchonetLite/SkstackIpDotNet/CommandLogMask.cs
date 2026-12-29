using System.Text.RegularExpressions;

namespace SkstackIpDotNet
{
    /// <summary>
    /// ログに出力するコマンド文字列(エコーバックを含む)から、認証情報を伏せる
    /// </summary>
    internal static partial class CommandLogMask
    {
        //SKSETPWD <LEN> <PWD> / SKSETPSK <LEN> <KEY> / SKSETKEY <INDEX> <KEY> / SKSETRBID <ID>
        [GeneratedRegex(@"(SKSETPWD \S+ |SKSETPSK \S+ |SKSETKEY \S+ |SKSETRBID ).+", RegexOptions.Singleline)]
        private static partial Regex CredentialPattern();

        internal static string Mask(string row)
            => row == null ? null : CredentialPattern().Replace(row, "$1***");
    }
}
