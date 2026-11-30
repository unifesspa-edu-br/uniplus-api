namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Classificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Prazos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class ReferenciaTemporalDosDados
{
    internal static Result RecusaDaFaseForaDoCronograma(ConfiguracaoDeclarada configuracao, ReferenciaTemporalDados? referencia)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return referencia is { Tipo: ReferenciaTipo.InicioFase or ReferenciaTipo.FimFase } and { FaseId: { } faseId }
            && !configuracao.Cronograma.CronogramaFases.Any(f => f.Id == faseId)
                ? Result.ValidationFailure([new FieldError("faseId", new DomainError(
                    "ReferenciaTemporalDados.FaseNaoPertenceAoProcesso",
                    "A fase de referência da data deve ser uma das fases do cronograma do processo."))])
                : Result.Success();
    }

    /// <summary>
    /// A fase do cronograma que ancora o período de inscrição do Edital — a de
    /// menor <see cref="FaseCronograma.Ordem"/> entre as que coletam inscrição, ou
    /// <see langword="null"/> quando o certame não coleta inscrição pelo sistema.
    /// </summary>
    /// <remarks>
    /// Nada impede mais de uma fase com <see cref="FaseCronograma.ColetaInscricao"/>, e a coleção
    /// preserva a ordem de ENTRADA, não a de <c>Ordem</c> — mesma armadilha que
    /// <see cref="ResolverDataReferenciaDados"/> documenta: o envelope escreve as fases ordenadas
    /// por <c>Ordem</c>, então escolher posicionalmente faria a reidratação eleger outra fase e
    /// quebrar o round-trip. <c>Ordem</c> é única por processo, o que torna a escolha determinística.
    /// <para>
    /// Havendo duas janelas de coleta, o período publicado é o da primeira. É consequência aceita:
    /// a segunda janela (tipicamente remanejamento) não estende o período declarado no Edital.
    /// </para>
    /// </remarks>
    public static FaseCronograma? FaseQueAncoraOPeriodoDeInscricao(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return FaseQueAncoraOPeriodoDeInscricao(configuracao.Cronograma.CronogramaFases, static f => f.ColetaInscricao, static f => f.Ordem);
    }

    /// <summary>A eleição da fase de referência da inscrição sobre qualquer representação de fase: a de menor ordem entre as que coletam inscrição.</summary>
    internal static TFase? FaseQueAncoraOPeriodoDeInscricao<TFase>(
        IEnumerable<TFase> fases, Func<TFase, bool> coletaInscricao, Func<TFase, int> ordem)
        where TFase : class =>
        fases.Where(coletaInscricao).OrderBy(ordem).FirstOrDefault();

    internal static DomainError FaseQueAncoraForaDoCronograma() => new(
        "ProcessoSeletivo.ReferenciaTemporalDadosFaseInexistente",
        "A fase usada como referência temporal de dados não pertence ao cronograma deste processo.");

    internal static bool CitaDado(ConfiguracaoDeclarada configuracao, string dado) =>
        ReferenciasVivas.DadosCitados(configuracao).Contains(dado, StringComparer.Ordinal);

    internal static FaseCronograma? FaseAncoraDaReferenciaTemporal(ConfiguracaoDeclarada configuracao, ReferenciaTemporalDados referencia) =>
        referencia.Tipo is ReferenciaTipo.InicioFase or ReferenciaTipo.FimFase
            ? configuracao.Cronograma.CronogramaFases.FirstOrDefault(f => f.Id == referencia.FaseId)
            : null;

    /// <summary>
    /// Resolve <see cref="ReferenciaTemporalDados"/> para a <see cref="DateOnly"/> concreta
    /// que o envelope congela como <c>dataReferenciaDados</c> — o
    /// mesmo par (Tipo, âncora) que <see cref="DatasDeReferenciaDosDados"/> já
    /// provou resolvível antes da transição chamar este método; aqui só se resolve, sem
    /// revalidar. A virada do dia UTC→local é a razão de existir deste método, em vez de o
    /// encoder ler <see cref="DateTimeOffset"/> cru.
    /// </summary>
    /// <returns>
    /// <see langword="null"/> quando nenhuma regra cita o dado informado — a resolução
    /// não foi provada nem é necessária, e congelar uma data não pedida por ninguém seria
    /// dado morto no envelope, não uma garantia a mais.
    /// </returns>
    /// <param name="fusoHorario">
    /// Zona em que a âncora vira dia civil. Vem da canonicalização — na publicação é o fuso
    /// institucional corrente, e ao provar uma versão já publicada é o que ela congelou. Deixar o
    /// método escolher a zona sozinho faria o envelope declarar um fuso no bloco de localidade e
    /// calcular a data por outro, congelando o dia civil errado numa versão imutável.
    /// </param>
    public static DateOnly? ResolverDataReferenciaDados(ConfiguracaoDeclarada configuracao, TimeZoneInfo fusoHorario, string dado)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        ArgumentNullException.ThrowIfNull(fusoHorario);

        return CitaDado(configuracao, dado) ? DataJaProvada(configuracao, fusoHorario) : null;
    }

    /// <summary>A data que a pendência da referência temporal já provou resolvível; só chega aqui quem passou por ela.</summary>
    private static DateOnly DataJaProvada(ConfiguracaoDeclarada configuracao, TimeZoneInfo fusoHorario)
    {
        if (configuracao.Coleta.ReferenciaTemporalDados is not { } referencia)
        {
            throw new InvalidOperationException(
                "Resolução de dataReferenciaDados sem configuracao.Coleta.ReferenciaTemporalDados configurada — PendenciaDaReferenciaTemporalDados deveria ter recusado a transição antes deste ponto.");
        }

        return DataDaReferencia(configuracao, referencia, fusoHorario)
            ?? throw new InvalidOperationException(
                "dataReferenciaDados não resolvível a partir do cronograma — PendenciaDaReferenciaTemporalDados deveria ter recusado a transição antes deste ponto.");
    }

    /// <summary>
    /// A data de referência que a configuração viva já resolve, para o rascunho em montagem: nula
    /// quando nenhuma regra cita o dado informado, quando a referência ainda não foi declarada ou
    /// quando a fase que a ancora ainda não tem a data. A publicação usa
    /// <see cref="ResolverDataReferenciaDados"/>, que recusa o que não resolve.
    /// </summary>
    public static DateOnly? DataReferenciaDadosEmMontagem(ConfiguracaoDeclarada configuracao, TimeZoneInfo fusoHorario, string dado)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        ArgumentNullException.ThrowIfNull(fusoHorario);
        return CitaDado(configuracao, dado) && configuracao.Coleta.ReferenciaTemporalDados is { } referencia ? DataDaReferencia(configuracao, referencia, fusoHorario) : null;
    }

    internal static DateOnly? DataDaReferencia(ConfiguracaoDeclarada configuracao, ReferenciaTemporalDados referencia, TimeZoneInfo fusoHorario) =>
        referencia.Tipo == ReferenciaTipo.DataEspecifica ? referencia.Data!.Value
        : InstanteQueAncora(configuracao, referencia) is { } instante ? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, fusoHorario).DateTime)
        : null;

    /// <summary>O instante da fase ou da inscrição em que a referência se ancora; ausente quando a fase ou o extremo não existe.</summary>
    private static DateTimeOffset? InstanteQueAncora(ConfiguracaoDeclarada configuracao, ReferenciaTemporalDados referencia) =>
        referencia.Tipo switch
        {
            ReferenciaTipo.InicioFase => FaseAncoraDaReferenciaTemporal(configuracao, referencia)?.Inicio,
            ReferenciaTipo.FimFase => FaseAncoraDaReferenciaTemporal(configuracao, referencia)?.Fim,
            ReferenciaTipo.FimInscricao => FimDaPrimeiraFaseDeInscricaoComFim(configuracao),
            _ => throw new InvalidOperationException($"Tipo de configuracao.Coleta.ReferenciaTemporalDados não reconhecido: {referencia.Tipo}."),
        };

    /// <summary>
    /// O fim da primeira fase, por ordem, que coleta inscrição e tem fim. A coleção de fases preserva a ordem de entrada,
    /// mas o envelope escreve as fases ordenadas por ordem: havendo mais de uma fase de coleta com fim, a fase publicada
    /// dependeria da ordem em que o chamador as passou, e a reidratação poderia escolher outra, quebrando o round-trip da
    /// sombra de verificação. Ordenar torna a escolha determinística.
    /// </summary>
    private static DateTimeOffset? FimDaPrimeiraFaseDeInscricaoComFim(ConfiguracaoDeclarada configuracao) =>
        configuracao.Cronograma.CronogramaFases
            .Where(static f => f.ColetaInscricao && f.Fim is not null)
            .OrderBy(static f => f.Ordem)
            .FirstOrDefault()?.Fim;
}
