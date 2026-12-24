namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que, fora do próprio cadastro, decide se ele pode receber o parecer no instante lido.</summary>
/// <param name="ConfiguracaoMudou">A recusa quando a configuração em vigor não é a do acesso decidido; nula quando é a mesma.</param>
/// <param name="ResultadoPublicado">Se já saiu resultado da etapa ou da fase da banca para a chamada.</param>
/// <param name="Inicio">A partir de quando o cadastro da convocação pode ser analisado.</param>
internal sealed record SituacaoParaOParecer(DomainError? ConfiguracaoMudou, bool ResultadoPublicado, InicioDaAnalise Inicio)
{
    /// <summary>As recusas pela situação do cadastro, todas juntas, na ordem em que a resposta as leva.</summary>
    /// <param name="avaliacao">O cadastro.</param>
    /// <param name="designacaoId">A designação de quem quer registrar o parecer.</param>
    /// <param name="documentos">Nulo quando não foram lidos, porque o cadastro não estava com quem quer registrar.</param>
    internal IReadOnlyList<DomainError> Recusas(AvaliacaoDaConvocacao avaliacao, Guid designacaoId, DocumentosRelidos? documentos) =>
        Ocorridas(
            ConfiguracaoMudou,
            ResultadoPublicado ? AvaliacaoDaConvocacaoErrors.ResultadoPublicado() : null,
            Inicio.Recusa(),
            avaliacao.RecusaParaConcluir(designacaoId),
            RecusaPelosDocumentos(documentos));

    // Sem envio não há documento, e a falta de documento a decidir não diria nada além disso.
    private static DomainError? RecusaPelosDocumentos(DocumentosRelidos? documentos)
    {
        if (documentos is null)
        {
            return null;
        }

        // O documento aproveitado de envio anterior tem comprovante, mas não é envio desta convocação.
        if (!documentos.EnviouNestaConvocacao)
        {
            return AvaliacaoDaConvocacaoErrors.SemEnvio();
        }

        return documentos.Itens.ADecidir.Count == 0 ? AvaliacaoDaConvocacaoErrors.SemItemADecidir() : null;
    }

    private static DomainError[] Ocorridas(params DomainError?[] recusas) => [.. recusas.OfType<DomainError>()];
}
