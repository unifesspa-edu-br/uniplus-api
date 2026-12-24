namespace Unifesspa.UniPlus.Selecao.Application.Queries.PareceresDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

public sealed record RelerParecerQuery(PedidoDeReleitura Pedido) : IQuery<Result<ParecerRelidoDto>>;
