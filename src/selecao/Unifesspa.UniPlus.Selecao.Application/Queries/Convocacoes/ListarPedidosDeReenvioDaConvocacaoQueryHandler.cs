namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public static class ListarPedidosDeReenvioDaConvocacaoQueryHandler
{
    public static async Task<Result<PedidosDeReenvioDaConvocacaoDto>> Handle(
        ListarPedidosDeReenvioDaConvocacaoQuery query,
        AcessoAConvocacao acesso,
        PedidosEntreguesDaConvocacao entregues,
        MontagemDosPedidosDaPessoa montagem,
        IUserContext userContext,
        RelogioDoEnvio relogio,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(entregues);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(relogio);

        Result<ConvocacoesDaPessoa> daPessoa = await acesso
            .ListarAsync(query.ProcessoSeletivoId, userContext, "ler os pedidos de reenvio", cancellationToken).ConfigureAwait(false);
        return await LerAsync(query, (daPessoa, relogio.Agora()), (entregues, montagem), cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<PedidosDeReenvioDaConvocacaoDto>> LerAsync(ListarPedidosDeReenvioDaConvocacaoQuery query,
        (Result<ConvocacoesDaPessoa> DaPessoa, Result<EnvioDasRespostas> Envio) acessado,
        (PedidosEntreguesDaConvocacao Entregues, MontagemDosPedidosDaPessoa Montagem) leitura, CancellationToken cancellationToken)
    {
        if (acessado.DaPessoa.IsFailure || acessado.Envio.IsFailure)
        {
            return Result<PedidosDeReenvioDaConvocacaoDto>.Failure(acessado.DaPessoa.Error ?? acessado.Envio.Error!);
        }

        return await DaConvocacaoAsync(query, (acessado.DaPessoa.Value!, acessado.Envio.Value!.Instante), leitura, cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task<Result<PedidosDeReenvioDaConvocacaoDto>> DaConvocacaoAsync(ListarPedidosDeReenvioDaConvocacaoQuery query,
        (ConvocacoesDaPessoa DaPessoa, DateTimeOffset Instante) lido,
        (PedidosEntreguesDaConvocacao Entregues, MontagemDosPedidosDaPessoa Montagem) leitura, CancellationToken cancellationToken)
    {
        (ConvocacoesDaPessoa daPessoa, DateTimeOffset instante) = lido;
        if (daPessoa.Convocacoes.FirstOrDefault(c => c.Convocacao.Id == query.ConvocacaoId) is not { } convocacao)
        {
            return NaoEncontrada();
        }

        EntregaDaPreAnalise entrega = await leitura.Entregues
            .LerAsync(daPessoa.Inscricao.Id, convocacao, instante, cancellationToken).ConfigureAwait(false);
        return Result<PedidosDeReenvioDaConvocacaoDto>.Success(await leitura.Montagem
            .MontarAsync(query.ProcessoSeletivoId, daPessoa.Inscricao, convocacao, entrega, cancellationToken).ConfigureAwait(false));
    }

    private static Result<PedidosDeReenvioDaConvocacaoDto> NaoEncontrada() =>
        Result<PedidosDeReenvioDaConvocacaoDto>.Failure(new DomainError(
            PreenchimentoDaConvocacaoErrorCodes.ConvocacaoNaoEncontrada, "Esta convocação não é da sua inscrição neste processo seletivo."));
}
