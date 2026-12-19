namespace Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

public sealed record ConsultarApuracaoDaHomologacaoQuery(PedidoDaApuracaoPaginada Pedido)
    : IQuery<Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>>;
