namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um resultado publicado contra o qual cabe recurso: o ato, o prazo que ele abriu e o que a versão do edital que rege o prazo diz
/// do recurso. A retificação posterior não muda o que vale para este prazo.
/// </summary>
public sealed record ResultadoRecorrivel(
    PrazoDeRecurso Prazo,
    AtoDoProcesso Ato,
    VersaoConfiguracao Versao,
    EnvelopeReidratado Envelope,
    RecursoContraOResultado Recurso,
    FormularioProcesso Formulario)
{
    internal Guid? ChamadaId => Ato.OcorrenciaDaPublicacao?.ChamadaId;

    /// <summary>O nome da fase ou da etapa em que a decisão foi tomada, que no resultado consolidado não é o lugar do recurso.</summary>
    internal string NomeDo(LugarDaDecisao lugar) => NomeNaConfiguracao(Envelope.Configuracao, lugar);

    /// <summary>O nome que a configuração dá à fase ou à etapa em que a decisão foi tomada.</summary>
    internal static string NomeNaConfiguracao(ConfiguracaoPublicada configuracao, LugarDaDecisao lugar) => lugar.EtapaProcessoId is { } etapaId
        ? configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == etapaId).Nome
        : configuracao.Cronograma.CronogramaFases.First(fase => fase.TipoFaseOrigemId == lugar.TipoFaseOrigemId).Citacao.Nome;

    internal PrazoDeRecursoAbertoDto PrazoParaExibir() => PrazoDeRecursoAbertoDto.De(Prazo);
}
