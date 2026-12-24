namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="Recusa">Por que o cálculo não aceita parecer; nula quando aceita.</param>
internal sealed record PareceresDoCalculo(DomainError? Recusa, TotaisDosPareceresDto Totais, IReadOnlyList<GrupoDeCausasDto> Grupos);

/// <summary>Conta, num cálculo, os pareceres das inscrições que a banca alcança e diz se ele aceita parecer.</summary>
internal sealed class SituacaoDosPareceresDoCalculo(ILeitorDoCalculoDasInscricoes calculos, ConferenciaDoCalculoDoParecer conferencia,
    InscricoesDaBancaNoCalculo inscricoes, DetalheDasInscricoesDaBanca detalhes)
{
    /// <param name="publicado">Se o resultado do item do cálculo já foi publicado.</param>
    internal async Task<PareceresDoCalculo> ObterAsync(
        Guid processoSeletivoId, Guid calculoId, AtoAutorizadoDaBanca ato, ConfiguracaoVigente versao, bool publicado, CancellationToken ct)
    {
        CalculoDaClassificacao calculo = await calculos.LerAsync(processoSeletivoId, calculoId, [], ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException("O cálculo lido no mesmo instante não foi encontrado.");
        IReadOnlyList<LinhaDoParecer> linhas = await inscricoes.ListarAsync(calculo, ato, versao, ct).ConfigureAwait(false);
        AvaliacaoDeclarada avaliacao = (await detalhes.EditalDoCalculoAsync(calculo, ct).ConfigureAwait(false)).Configuracao.Avaliacao;
        DomainError? recusa = await conferencia.RecusaAsync(calculo, versao, publicado, ct).ConfigureAwait(false);
        return new(recusa, Totais(linhas), Grupos(linhas, avaliacao));
    }

    private static TotaisDosPareceresDto Totais(IReadOnlyList<LinhaDoParecer> linhas) => new(linhas.Count,
        linhas.Count(static linha => linha.Parecer is SituacaoDoParecerNoCalculo.Vale),
        linhas.Count(static linha => linha.Parecer is null),
        linhas.Count(static linha => linha.Parecer is SituacaoDoParecerNoCalculo.DeixouDeValer));

    private static IReadOnlyList<GrupoDeCausasDto> Grupos(IReadOnlyList<LinhaDoParecer> linhas, AvaliacaoDeclarada avaliacao) =>
        [.. linhas.Where(static linha => linha.Grupo is not null).GroupBy(static linha => linha.Grupo!)
            .Select(grupo => new GrupoDeCausasDto(grupo.Key, CausasDaEliminacaoNoCalculo.Das(grupo.First().Causas, avaliacao), grupo.Count(), grupo.Count(static linha => linha.Pendente)))
            .OrderByDescending(static grupo => grupo.Inscricoes).ThenBy(static grupo => grupo.Grupo, StringComparer.Ordinal)];
}
