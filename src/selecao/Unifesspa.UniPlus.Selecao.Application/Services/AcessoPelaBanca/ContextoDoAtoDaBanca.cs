namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um ato da banca com o que se diz dela a quem pergunta: a ordem da fase e como a configuração cita a banca.</summary>
/// <param name="Ato">O ato em que a permissão se decide.</param>
/// <param name="Ordem">A ordem da fase da banca no cronograma.</param>
/// <param name="Rotulo">O nome do tipo da banca.</param>
/// <param name="Posicao">A posição da banca entre as do mesmo tipo.</param>
/// <param name="Citacao">Como a configuração cita a banca.</param>
internal sealed record ContextoDoAtoDaBanca(AtoAutorizadoDaBanca Ato, int Ordem, string Rotulo, int Posicao, string Citacao)
{
    /// <summary>
    /// Os contextos dos atos que a configuração vigente lida resolve, na ordem das fases e, na mesma fase, pelo tipo e pela
    /// posição da banca. O processo sem versão vigente não tem contexto; qualquer outra falha de leitura é devolvida.
    /// </summary>
    internal static Result<IReadOnlyList<ContextoDoAtoDaBanca>> DaLeitura(
        Result<ConfiguracaoVigente> vigente, Func<ConfiguracaoVigente, IReadOnlyList<AtoAutorizadoDaBanca>> atos)
    {
        if (vigente.IsFailure)
        {
            return vigente.Error!.Code.EndsWith(".VigenteAusente", StringComparison.Ordinal)
                ? Result<IReadOnlyList<ContextoDoAtoDaBanca>>.Success([])
                : Result<IReadOnlyList<ContextoDoAtoDaBanca>>.Failure(vigente.Error!);
        }

        return Result<IReadOnlyList<ContextoDoAtoDaBanca>>.Success(Ordenados(vigente.Value!.Configuracao, atos(vigente.Value!)));
    }

    private static IReadOnlyList<ContextoDoAtoDaBanca> Ordenados(
        ConfiguracaoPublicada configuracao, IReadOnlyList<AtoAutorizadoDaBanca> atos) =>
        [.. atos.Select(ato => Montar(configuracao, ato))
            .OrderBy(c => c.Ordem).ThenBy(c => c.Rotulo, StringComparer.Ordinal).ThenBy(c => c.Posicao).ThenBy(c => c.Ato.Vinculos.BancaId)];

    private static ContextoDoAtoDaBanca Montar(ConfiguracaoPublicada configuracao, AtoAutorizadoDaBanca ato)
    {
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases.First(f => f.Id == ato.Fase.FaseId);
        IEnumerable<BancaDeclarada> declaradas = fase.Declaracao().Bancas.Declaradas;
        if (ato.Vinculos.EtapaId is { } etapaId)
            declaradas = configuracao.Avaliacao.Etapas.First(e => e.Id == etapaId).Declaracao().Bancas.Declaradas;
        ChaveLocal chave = ato.Vinculos.EtapaId is { } id
            ? configuracao.Avaliacao.Etapas.First(e => e.Id == id).Bancas.First(b => b.Id == ato.Vinculos.BancaId).Chave
            : fase.BancasRequeridas.First(b => b.Id == ato.Vinculos.BancaId).Chave;
        BancaDeclarada banca = declaradas.First(b => b.Chave == chave);
        return new ContextoDoAtoDaBanca(ato, fase.Ordem, banca.Tipo.Codigo.Rotulo(), banca.PosicaoNoTipo, banca.Citacao);
    }
}
