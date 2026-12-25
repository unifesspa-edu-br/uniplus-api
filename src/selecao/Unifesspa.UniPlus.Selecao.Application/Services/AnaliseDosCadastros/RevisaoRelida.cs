namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere, com os bloqueios já tomados, se o cadastro ainda está na versão que a pessoa leu.</summary>
internal static class RevisaoRelida
{
    /// <summary>A recusa quando o cadastro já não está na versão informada; nula quando está.</summary>
    /// <param name="documentos">Nulo quando não foram lidos, porque o cadastro não estava com quem faz o pedido.</param>
    /// <param name="precondicao">A versão do cadastro que a pessoa informou.</param>
    /// <param name="versaoDaAvaliacao">A versão da linha da avaliação no banco, lida depois dos bloqueios.</param>
    // Sem os documentos lidos, o cadastro passou a estar com a pessoa depois que ela o abriu; com um envio depois da leitura,
    // os documentos conferidos já não são os atuais.
    internal static DomainError? Recusa(DocumentosRelidos? documentos, PrecondicaoIfMatch precondicao, uint versaoDaAvaliacao) =>
        documentos is null or { EnvioDepoisDaLeitura: true }
            ? AvaliacaoDaConvocacaoErrors.PrecondicaoFalhou()
            : RevisaoDoCadastro.RecusaDaPrecondicao(
                precondicao, versaoDaAvaliacao, documentos.ComprovantesDaRevisao, documentos.EscolhaDaListaId);
}
