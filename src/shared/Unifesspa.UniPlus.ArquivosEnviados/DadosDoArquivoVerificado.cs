namespace Unifesspa.UniPlus.ArquivosEnviados;

public static class DadosDoArquivoVerificado
{
    public static void Conferir(long tamanhoBytes, long tamanhoMaximo, string hashSha256, string chave, string chavePrevista)
    {
        ConferirTamanhoEHash(tamanhoBytes, tamanhoMaximo, hashSha256);
        if (!string.Equals(chave, chavePrevista, StringComparison.Ordinal))
            throw new ArgumentException("A chave deve corresponder à cópia confirmada.", nameof(chave));
    }

    public static void ConferirTamanhoEHash(long tamanhoBytes, long tamanhoMaximo, string hashSha256)
    {
        if (tamanhoBytes <= 0 || tamanhoBytes > tamanhoMaximo)
            throw new ArgumentOutOfRangeException(nameof(tamanhoBytes));
        if (hashSha256 is null || hashSha256.Length != 64 || !hashSha256.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f')))
            throw new ArgumentException("Informe um SHA-256 em hexadecimal minúsculo.", nameof(hashSha256));
    }
}
