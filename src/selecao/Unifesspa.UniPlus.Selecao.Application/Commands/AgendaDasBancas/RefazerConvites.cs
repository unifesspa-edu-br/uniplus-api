namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed record RefazerConvitesDasBancas(Guid ProcessoSeletivoId, IReadOnlyList<Guid> BancaIds);

public static class RefazerConvitesDasBancasHandler
{
    public static async Task<IEnumerable<object>> Handle(RefazerConvitesDasBancas pedido, IAgendaDasBancasRepository agenda,
        IUnitOfWork unidade, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(agenda);
        ArgumentNullException.ThrowIfNull(unidade);
        ArgumentNullException.ThrowIfNull(relogio);
        IReadOnlyList<SessaoAgendada> sessoes = await agenda.ListarSessoesFuturasComSalasAsync(
            pedido.ProcessoSeletivoId, pedido.BancaIds, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        List<object> mensagens = [];
        foreach (SessaoAgendada sessao in sessoes) PedidosDeAtualizacaoDasSalas.PedirConvites(sessao, mensagens);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return mensagens;
    }
}
