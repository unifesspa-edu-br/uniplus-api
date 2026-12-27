namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// O julgamento cujo recurso a pessoa pode ler, já registrado o acesso. A permissão que o abriu vale para toda classe que o
/// recurso usa, só nesta consulta; o item sensível sem base legal continua sem sair (ADR-0153).
/// </summary>
internal sealed record RecursoAbertoPelaBanca(JulgamentoDeRecurso Julgamento, DecisaoPermitida Decisao)
{
    internal DecisoesDaProjecao Permissoes() => new(
        (from natureza in new[] { NaturezaDoItem.Dado, NaturezaDoItem.Arquivo }
         from classe in Enum.GetValues<ClassificacaoDeProtecao>()
         select (natureza, classe))
        .ToDictionary(static par => par, _ => Decisao));
}
