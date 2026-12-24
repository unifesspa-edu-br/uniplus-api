namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que, fora do próprio cadastro, decide se ele pode receber o parecer no instante lido.</summary>
/// <param name="DaBanca">Se a configuração em vigor mudou depois do acesso decidido e se o resultado da chamada já saiu.</param>
/// <param name="Inicio">A partir de quando o cadastro da convocação pode ser analisado.</param>
internal sealed record SituacaoParaOParecer(SituacaoDaBancaNaChamada DaBanca, InicioDaAnalise Inicio)
{
    /// <summary>As recusas pela situação do cadastro, todas juntas, na ordem em que a resposta as leva.</summary>
    /// <param name="avaliacao">O cadastro.</param>
    /// <param name="designacaoId">A designação de quem quer registrar o parecer.</param>
    /// <param name="documentos">Nulo quando não foram lidos, porque o cadastro não estava com quem quer registrar.</param>
    internal IReadOnlyList<DomainError> Recusas(AvaliacaoDaConvocacao avaliacao, Guid designacaoId, DocumentosRelidos? documentos) =>
        Ocorridas([.. DaChamada(), avaliacao.RecusaParaConcluir(designacaoId), RecusaPelosDocumentos(documentos)]);

    /// <summary>
    /// As recusas pela situação do cadastro que a banca decide por votação: nele ninguém assume o cadastro, e a votação não depende
    /// de haver documento a decidir.
    /// </summary>
    /// <param name="enviouNestaConvocacao">Se algum formulário foi enviado nesta convocação.</param>
    internal IReadOnlyList<DomainError> RecusasNaVotacao(bool enviouNestaConvocacao) =>
        Ocorridas([.. DaChamada(), enviouNestaConvocacao ? null : AvaliacaoDaConvocacaoErrors.SemEnvio()]);

    /// <summary>
    /// As recusas pela situação do cadastro e, por último, a da inscrição cancelada, cada uma como recusa que não é de um campo.
    /// </summary>
    /// <param name="daSituacao">As recusas pela situação do cadastro.</param>
    /// <param name="cancelada">Nula quando a inscrição não está cancelada.</param>
    internal static FieldError[] JuntasComAInscricaoCancelada(IEnumerable<DomainError> daSituacao, DomainError? cancelada) =>
        [.. daSituacao.Append(cancelada).OfType<DomainError>().Select(static recusa => new FieldError(null, recusa))];

    // Vêm da chamada, e não de quem decide o cadastro.
    private DomainError?[] DaChamada() => [DaBanca.ConfiguracaoMudou, DaBanca.RecusaPeloResultado(), Inicio.Recusa()];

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
