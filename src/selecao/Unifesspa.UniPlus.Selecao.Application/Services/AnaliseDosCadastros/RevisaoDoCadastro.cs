namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using System.Buffers.Binary;
using System.Security.Cryptography;

/// <summary>
/// O <c>ETag</c> do cadastro que quem avalia abriu. Muda quando a avaliação muda (atribuição, parecer ou devolução) e quando a pessoa
/// convocada envia os documentos de novo. A consulta e as operações sobre o cadastro usam esta função, para que o valor lido seja o conferido.
/// </summary>
public static class RevisaoDoCadastro
{
    private const int BytesDaVersao = sizeof(uint);
    private const int BytesDoIdentificador = 16;

    /// <summary>
    /// O valor do cabeçalho, com as aspas: o SHA-256 da versão da avaliação e dos comprovantes vigentes, em qualquer ordem.
    /// </summary>
    /// <param name="versaoDaAvaliacao">A versão da linha da avaliação no banco, a mesma do controle de concorrência.</param>
    /// <param name="comprovantesVigentes">Os identificadores dos comprovantes que valem para o cadastro; vazio quando não houve envio.</param>
    public static string ETagDe(uint versaoDaAvaliacao, IReadOnlyCollection<Guid> comprovantesVigentes)
    {
        ArgumentNullException.ThrowIfNull(comprovantesVigentes);

        Guid[] emOrdem = [.. comprovantesVigentes.Distinct().Order()];
        byte[] conteudo = new byte[BytesDaVersao + (emOrdem.Length * BytesDoIdentificador)];
        BinaryPrimitives.WriteUInt32BigEndian(conteudo, versaoDaAvaliacao);
        for (int indice = 0; indice < emOrdem.Length; indice++)
        {
            emOrdem[indice].TryWriteBytes(conteudo.AsSpan(BytesDaVersao + (indice * BytesDoIdentificador)), bigEndian: true, out _);
        }

        return $"\"{Convert.ToHexStringLower(SHA256.HashData(conteudo))}\"";
    }
}
