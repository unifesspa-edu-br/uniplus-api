namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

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
    internal Guid? ChamadaId => Ato.PublicacaoComContexto?.Contexto?.ChamadaId;

    internal PrazoDeRecursoAbertoDto PrazoParaExibir() => new(Prazo.InicioDaAdmissao, Prazo.InicioDaContagem, Prazo.FimExclusivo);
}
