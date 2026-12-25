namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>O que, fora da linha do próprio cadastro, decide se ele pode ser devolvido no instante lido.</summary>
/// <param name="DaBanca">Se a configuração em vigor mudou depois do acesso decidido e se o resultado da chamada já saiu.</param>
/// <param name="InscricaoCancelada">A recusa quando a inscrição está cancelada; nula quando não está.</param>
/// <param name="Decidida">A votação que decidiu o cadastro ainda sem parecer; nula nos outros casos.</param>
internal sealed record SituacaoParaADevolucao(
    SituacaoDaBancaNaChamada DaBanca, DomainError? InscricaoCancelada, VotacaoDaAvaliacao? Decidida)
{
    /// <summary>As recusas pela situação do cadastro, todas juntas, na ordem em que a resposta as leva.</summary>
    internal IReadOnlyList<DomainError> Recusas(AvaliacaoDaConvocacao avaliacao) => Ocorridas(
        DaBanca.ConfiguracaoMudou, DaBanca.RecusaPeloResultado(), avaliacao.RecusaParaDevolver(Decidida), InscricaoCancelada);

    private static DomainError[] Ocorridas(params DomainError?[] recusas) => [.. recusas.OfType<DomainError>()];
}
