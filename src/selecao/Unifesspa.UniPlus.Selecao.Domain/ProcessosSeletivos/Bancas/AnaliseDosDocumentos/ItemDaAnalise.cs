namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Um documento que a banca decide: uma exigência de uma pessoa da família. O mesmo arquivo em duas exigências forma dois itens.
/// </summary>
/// <param name="ItemId">O identificador do item, calculado por <see cref="IdentificadorDe"/>.</param>
/// <param name="ExigenciaId">A exigência de documento.</param>
/// <param name="OcorrenciaId">A referência da pessoa da família no formulário; nula quando a exigência é da própria pessoa candidata.</param>
/// <param name="Apresentado">Se há arquivo para analisar. O que não foi apresentado também precisa de decisão quando é obrigatório ou muda o resultado.</param>
/// <param name="PedeDataDeEmissao">Se a exigência tem prazo de emissão.</param>
/// <param name="PedeDataDeVencimento">Se a exigência só aceita documento válido.</param>
public sealed record ItemDaAnalise(
    Guid ItemId, Guid ExigenciaId, string? OcorrenciaId, bool Apresentado, bool PedeDataDeEmissao, bool PedeDataDeVencimento)
{
    private const int TamanhoDoIdentificador = 16;
    private const byte SemOcorrencia = 0;
    private const byte ComOcorrencia = 1;

    /// <summary>
    /// O identificador do item, sempre o mesmo para a mesma avaliação, exigência e ocorrência. A consulta e o registro do parecer
    /// usam esta função, e por isso o item não precisa de tabela própria. Mudar o cálculo muda os identificadores já gravados.
    /// </summary>
    /// <returns>
    /// Um UUID versão 8 com os primeiros 16 bytes do SHA-256 de: avaliação e exigência (16 bytes cada, do mais para o menos
    /// significativo), um byte que diz se há ocorrência (0 ou 1) e a ocorrência em UTF-8.
    /// </returns>
    public static Guid IdentificadorDe(Guid avaliacaoId, Guid exigenciaId, string? ocorrenciaId)
    {
        byte[] conteudo =
        [
            .. avaliacaoId.ToByteArray(bigEndian: true),
            .. exigenciaId.ToByteArray(bigEndian: true),
            ocorrenciaId is null ? SemOcorrencia : ComOcorrencia,
            .. Encoding.UTF8.GetBytes(ocorrenciaId ?? string.Empty),
        ];

        return ComoUuid(SHA256.HashData(conteudo)[..TamanhoDoIdentificador]);
    }

    // Os bits de versão e de variante que a RFC 9562 reserva no UUID versão 8.
    private static Guid ComoUuid(byte[] bytes)
    {
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x80);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes, bigEndian: true);
    }
}
