namespace Unifesspa.UniPlus.Selecao.Application.Commands.MotivosDeDecisao;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Payload do <c>POST /api/selecao/admin/motivos-de-decisao</c> (UNI-REQ-0283). Tipo e sentido
/// trafegam como código textual canônico UPPER_SNAKE, e não como valor de enum, para que o wire
/// não dependa da ordem de declaração no C#. A subclassificação só é aceita no tipo que a define
/// (o fundamento, na isenção da taxa, onde é obrigatória) ou a admite (a falta de envio, na análise documental).
/// </summary>
public sealed record CriarMotivoDeDecisaoCommand(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")][property: AceitaCodigosDe<TipoMotivoDeDecisao>] string? Tipo,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Codigo,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Descricao,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")][property: AceitaCodigosDe<SentidoDoMotivo>] string? Sentido,
    [property: AceitaCodigosDe<FundamentoIsencao>][property: AceitaCodigosDe<SubclassificacaoDaAnaliseDocumental>]
    string? Subclassificacao = null) : ICommand<Result<Guid>>;
