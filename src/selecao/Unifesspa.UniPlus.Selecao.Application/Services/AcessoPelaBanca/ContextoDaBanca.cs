namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma banca em que o ato pode ser praticado, com as regras que a configuração vigente declara.</summary>
/// <param name="Ato">O ato sobre o qual o acesso se decide.</param>
/// <param name="OrdemDaFase">A ordem da fase da banca no cronograma.</param>
/// <param name="Banca">A banca da fase ou da etapa, com a posição dela entre as do mesmo tipo.</param>
/// <param name="Nome">O nome que a unidade deu à banca ou, sem ele, a citação dela na configuração.</param>
internal sealed record ContextoDaBanca(AtoAutorizadoDaBanca Ato, int OrdemDaFase, BancaDeclarada Banca, string Nome)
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
            ? Result<IReadOnlyList<ContextoDaBanca>>.Success(EmOrdem(resolvidos.Value!.Select(ato => Do(vigente.Value!, ato))))
            : Result<IReadOnlyList<ContextoDaBanca>>.Failure(resolvidos.Error!);
    }

    private static IReadOnlyList<ContextoDaBanca> EmOrdem(IEnumerable<ContextoDaBanca> contextos) =>
        [.. contextos.OrderBy(static contexto => contexto.OrdemDaFase)
            .ThenBy(static contexto => contexto.Banca.Tipo.Codigo.Rotulo(), StringComparer.Ordinal)
            .ThenBy(static contexto => contexto.Banca.PosicaoNoTipo).ThenBy(static contexto => contexto.Ato.Vinculos.BancaId)];

    private static ContextoDaBanca Do(ConfiguracaoVigente vigente, AtoAutorizadoDaBanca ato)
    {
        ConfiguracaoPublicada configuracao = vigente.Configuracao;
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases.First(candidata => candidata.Id == ato.Fase.FaseId);
        IReadOnlyList<BancaDeclarada> doLugar = ato.Vinculos.EtapaId is { } etapaId
            ? configuracao.Avaliacao.Etapas.First(etapa => etapa.Id == etapaId).Declaracao().Bancas.Declaradas
            : fase.Declaracao().Bancas.Declaradas;
        BancaDeclarada banca = doLugar.First(banca => banca.Id == ato.Vinculos.BancaId);
        return new(ato, fase.Ordem, banca, vigente.BancasDaUnidade.NomeDa(banca.Id) ?? banca.Citacao);
    }
}
