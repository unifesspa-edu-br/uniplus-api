namespace Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

public sealed record ConsultarContaParaPortariaQuery(Guid ProcessoId, Guid PortariaId, LeitorDoCorpoDaConsulta LeitorDoCorpo)
    : IQuery<Result<ContaParaPortariaDto>>
{
    public override string ToString() => $"{nameof(ConsultarContaParaPortariaQuery)} {{ ProcessoId = {ProcessoId}, PortariaId = {PortariaId} }}";
}
