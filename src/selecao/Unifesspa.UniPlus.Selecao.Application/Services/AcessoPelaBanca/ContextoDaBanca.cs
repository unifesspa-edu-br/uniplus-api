namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma banca em que o ato pode ser praticado, como a configuração vigente a declara.</summary>
/// <param name="Ato">O ato sobre o qual o acesso se decide.</param>
/// <param name="OrdemDaFase">A ordem da fase da banca no cronograma.</param>
/// <param name="Banca">A banca declarada na fase ou na etapa.</param>
internal sealed record ContextoDaBanca(AtoAutorizadoDaBanca Ato, int OrdemDaFase, BancaDeclarada Banca)
{
    /// <summary>
    /// As bancas dos atos, na ordem das fases e, em cada uma, pelo tipo e pela posição da banca. O processo sem configuração vigente
    /// não tem banca, e a lista vem vazia; o que não existe ou não pôde ser lido é recusado.
    /// </summary>
    internal static Result<IReadOnlyList<ContextoDaBanca>> Dos(
        Result<ConfiguracaoVigente> vigente, Func<ConfiguracaoVigente, IReadOnlyList<AtoAutorizadoDaBanca>> atos)
    {
        Result<IReadOnlyList<AtoAutorizadoDaBanca>> resolvidos = vigente.IsSuccess
            ? Result<IReadOnlyList<AtoAutorizadoDaBanca>>.Success(atos(vigente.Value!))
            : ResolvedorDoAtoDaBancaDoInep.SemContextosOuRecusa(vigente.Error!);
        return resolvidos.IsSuccess
            ? Result<IReadOnlyList<ContextoDaBanca>>.Success(EmOrdem(resolvidos.Value!.Select(ato => Do(vigente.Value!.Configuracao, ato))))
            : Result<IReadOnlyList<ContextoDaBanca>>.Failure(resolvidos.Error!);
    }

    private static IReadOnlyList<ContextoDaBanca> EmOrdem(IEnumerable<ContextoDaBanca> contextos) =>
        [.. contextos.OrderBy(static contexto => contexto.OrdemDaFase)
            .ThenBy(static contexto => contexto.Banca.Tipo.Codigo.Rotulo(), StringComparer.Ordinal)
            .ThenBy(static contexto => contexto.Banca.PosicaoNoTipo).ThenBy(static contexto => contexto.Ato.Vinculos.BancaId)];

    private static ContextoDaBanca Do(ConfiguracaoPublicada configuracao, AtoAutorizadoDaBanca ato)
    {
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases.First(candidata => candidata.Id == ato.Fase.FaseId);
        return new(ato, fase.Ordem, ato.Vinculos.EtapaId is { } etapaId
            ? DaEtapa(configuracao.Avaliacao.Etapas.First(etapa => etapa.Id == etapaId), ato.Vinculos.BancaId)
            : DaFase(fase, ato.Vinculos.BancaId));
    }

    private static BancaDeclarada DaEtapa(EtapaProcesso etapa, Guid bancaId)
    {
        ChaveLocal chave = etapa.Bancas.First(banca => banca.Id == bancaId).Chave;
        return etapa.Declaracao().Bancas.Declaradas.First(banca => banca.Chave == chave);
    }

    private static BancaDeclarada DaFase(FaseCronograma fase, Guid bancaId)
    {
        ChaveLocal chave = fase.BancasRequeridas.First(banca => banca.Id == bancaId).Chave;
        return fase.Declaracao().Bancas.Declaradas.First(banca => banca.Chave == chave);
    }
}
