namespace Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Wolverine.Attributes;

public static class ListarSessoesDaBancaQueryHandler
{
    [NonTransactional]
    public static Task<PaginaDaAgenda<SessaoAgendadaDto>> Handle(
        ListarSessoesDaBancaQuery query, ListagemDasSessoes listagem, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(listagem);
        return listagem.ListarAsync(query, cancellationToken);
    }
}
