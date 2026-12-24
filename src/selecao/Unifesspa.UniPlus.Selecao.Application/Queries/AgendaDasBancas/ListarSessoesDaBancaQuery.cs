namespace Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Uma página das sessões da banca, por início.</summary>
public sealed record ListarSessoesDaBancaQuery(Guid ProcessoSeletivoId, AcessoAAgendaDasBancas Acesso, Guid? ChamadaId, PaginaPedida Pagina)
    : IQuery<PaginaDaAgenda<SessaoAgendadaDto>>;
