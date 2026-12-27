namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>Decide o recurso, no sentido apurado na votação ou no do motivo, e conclui o julgamento.</summary>
/// <param name="Alvo">O julgamento e o ato em que o acesso foi decidido.</param>
/// <param name="Pedido">A proposta, o motivo, a justificativa e os itens do edital; só a proposta aparece na impressão do registro.</param>
public sealed record DecidirJulgamentoDeRecursoCommand(AlvoDoAtoNoJulgamento Alvo, PedidoDeDecisao Pedido)
    : ICommand<Result<ReciboDaDecisaoDoRecursoDto>>;
