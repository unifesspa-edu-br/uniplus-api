namespace Unifesspa.UniPlus.Selecao.Application.Queries.PareceresDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

public sealed record ListarIdentificadoresComParecerQuery(PedidoDeConsulta Pedido) : IQuery<Result<PaginaDaConsulta<IdentificadorDaInscricaoAvaliadaDto>>>;
