namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O prazo que a publicação de um item do edital abre: o do recurso, da fase ou da etapa, que aponta aquele resultado
/// preliminar na versão publicada. Cada resultado preliminar tem no máximo um recurso (UNI-REQ-0080).
/// </summary>
public static class PrazoDoResultadoPreliminar
{
    /// <summary>
    /// Conta o prazo a partir da publicação, com a convenção, a localidade e o calendário da versão publicada. Sem recurso contra
    /// o item, não há prazo e o valor é nulo. O calendário que não cobre o prazo inteiro é recusado.
    /// </summary>
    /// <param name="configuracao">A configuração da versão que rege a publicação.</param>
    /// <param name="calendario">O calendário copiado para a mesma versão.</param>
    /// <param name="itemPublicadoId">O identificador do item naquela versão.</param>
    /// <param name="publicadoEm">O instante gravado no ato.</param>
    /// <param name="fuso">O fuso que determina as datas.</param>
    public static Result<PeriodoDoPrazoDeRecurso?> Calcular(
        ConfiguracaoPublicada configuracao, CalendarioDiasUteisCongelado? calendario, Guid itemPublicadoId, DateTimeOffset publicadoEm, TimeZoneInfo fuso)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(fuso);

        if (PrazoDeInterposicao(configuracao, itemPublicadoId) is not { } prazo)
        {
            return Result<PeriodoDoPrazoDeRecurso?>.Success(null);
        }

        Result<PeriodoDoPrazoDeRecurso> periodo = ContagemDoPrazoDeRecurso.Calcular(
            publicadoEm, Convencao(configuracao.Cronograma), prazo, DiasUteis(configuracao.Cronograma, calendario, fuso));

        return periodo.IsFailure
            ? Result<PeriodoDoPrazoDeRecurso?>.ValidationFailure(periodo.Errors)
            : Result<PeriodoDoPrazoDeRecurso?>.Success(periodo.Value);
    }

    private static PrazoDoRecurso? PrazoDeInterposicao(ConfiguracaoPublicada configuracao, Guid itemPublicadoId) =>
        configuracao.Cronograma.CronogramaFases
            .Select(static fase => fase.RegraRecurso)
            .Where(regra => regra?.ProdutoAncoraId == itemPublicadoId)
            .Select(static regra => regra!.Parametros)
            .Concat(configuracao.Avaliacao.Etapas
                .SelectMany(static etapa => etapa.Recursos)
                .Where(recurso => recurso.ProdutoAncoraId == itemPublicadoId)
                .Select(static recurso => recurso.Parametros))
            .SingleOrDefault()?.PrazoDeInterposicao;

    private static ConvencaoDeContagemDoPrazo Convencao(CronogramaDeclarado cronograma) =>
        CatalogoDe<ConvencaoDeContagemDoPrazo>.Obter(
            (cronograma.AlgoritmoContagemPrazo ?? throw SemDadoDaContagem("a convenção de contagem")).Codigo);

    private static DiasUteisDaLocalidade DiasUteis(CronogramaDeclarado cronograma, CalendarioDiasUteisCongelado? calendario, TimeZoneInfo fuso) =>
        DiasUteisDaLocalidade.De(
            calendario ?? throw SemDadoDaContagem("o calendário"), cronograma.Localidade ?? throw SemDadoDaContagem("a localidade"), fuso);

    private static InvalidOperationException SemDadoDaContagem(string dado) =>
        new($"A versão publicada tem recurso sem {dado}; a publicação da versão exige esse dado quando há recurso.");
}
