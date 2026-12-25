namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using System.Buffers.Binary;
using System.Security.Cryptography;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O <c>ETag</c> do cadastro que quem avalia abriu. Muda quando a avaliação muda (atribuição, parecer ou devolução), quando a pessoa
/// convocada envia de novo documentos ou respostas de que o cadastro foi lido e quando a unidade escolhe outra lista de conferência.
/// A consulta e as operações sobre o cadastro usam esta função, para que o valor lido seja o conferido.
/// </summary>
public static class RevisaoDoCadastro
{
    private const int BytesDaVersao = sizeof(uint);
    private const int BytesDoIdentificador = 16;

    /// <summary>
    /// O valor do cabeçalho, com as aspas: o SHA-256 da versão da avaliação, dos comprovantes de que o cadastro foi lido, em qualquer
    /// ordem, e da escolha da lista de conferência, quando há uma.
    /// </summary>
    /// <param name="versaoDaAvaliacao">A versão da linha da avaliação no banco, a mesma do controle de concorrência.</param>
    /// <param name="comprovantesVigentes">Os identificadores dos comprovantes que trouxeram os documentos e as respostas lidos; vazio quando não houve envio.</param>
    /// <param name="escolhaDaListaId">A escolha da lista de conferência lida; nula quando a unidade não escolheu.</param>
    public static string ETagDe(uint versaoDaAvaliacao, IReadOnlyCollection<Guid> comprovantesVigentes, Guid? escolhaDaListaId)
    {
        ArgumentNullException.ThrowIfNull(comprovantesVigentes);

        // A escolha vai depois dos comprovantes: sem ela, o valor é o mesmo de um cadastro que nunca teve lista escolhida.
        Guid[] emOrdem = [.. comprovantesVigentes.Distinct().Order(), .. escolhaDaListaId is { } escolha ? [escolha] : Array.Empty<Guid>()];
        byte[] conteudo = new byte[BytesDaVersao + (emOrdem.Length * BytesDoIdentificador)];
        BinaryPrimitives.WriteUInt32BigEndian(conteudo, versaoDaAvaliacao);
        for (int indice = 0; indice < emOrdem.Length; indice++)
        {
            emOrdem[indice].TryWriteBytes(conteudo.AsSpan(BytesDaVersao + (indice * BytesDoIdentificador)), bigEndian: true, out _);
        }

        return $"\"{Convert.ToHexStringLower(SHA256.HashData(conteudo))}\"";
    }

    /// <summary>
    /// Recusa a operação que não informa qual versão do cadastro leu. O curinga <c>*</c> não informa: aceitá-lo gravaria sobre um
    /// cadastro que a pessoa não viu.
    /// </summary>
    public static Result ExigirPrecondicao(PrecondicaoIfMatch precondicao)
    {
        ArgumentNullException.ThrowIfNull(precondicao);
        return precondicao.Presente && precondicao != PrecondicaoIfMatch.Curinga
            ? Result.Success()
            : Result.Failure(AvaliacaoDaConvocacaoErrors.PrecondicaoRequerida());
    }

    /// <summary>A recusa quando a versão informada falta ou não é a atual; nula quando é.</summary>
    internal static DomainError? RecusaDaPrecondicao(PrecondicaoIfMatch precondicao, uint versaoDaAvaliacao,
        IReadOnlyCollection<Guid> comprovantesVigentes, Guid? escolhaDaListaId)
    {
        Result exigida = ExigirPrecondicao(precondicao);
        if (exigida.IsFailure)
        {
            return exigida.Error;
        }

        return precondicao.Casa(ETagDe(versaoDaAvaliacao, comprovantesVigentes, escolhaDaListaId))
            ? null
            : AvaliacaoDaConvocacaoErrors.PrecondicaoFalhou();
    }
}
