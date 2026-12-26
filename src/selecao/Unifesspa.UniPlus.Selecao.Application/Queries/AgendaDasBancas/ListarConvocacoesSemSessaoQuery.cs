namespace Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Uma página das convocações encaminhadas à banca que não têm sessão, por número da inscrição. A rota já conferiu que quem consulta pode agendar.</summary>
public sealed record ListarConvocacoesSemSessaoQuery(Guid ProcessoSeletivoId, AcessoAAgendaDasBancas Acesso, Guid? ChamadaId, PaginaPedida Pagina)
    : IQuery<PaginaDaAgenda<ConvocacaoSemSessaoDto>>;
