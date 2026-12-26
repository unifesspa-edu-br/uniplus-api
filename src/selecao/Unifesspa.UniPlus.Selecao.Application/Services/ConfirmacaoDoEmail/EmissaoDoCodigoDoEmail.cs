namespace Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;

using Abstractions;

using Convocacoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Domain.ValueObjects;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Confirmacao;
using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>
/// Grava o código novo, apaga o resumo do anterior, cancela o e-mail dele que ainda não saiu e devolve a mensagem de
/// envio.
/// </summary>
public sealed class EmissaoDoCodigoDoEmail(
    IConfirmacaoDoEmailDaBancaRepository confirmacoes,
    IResumoDoCodigoDoEmail resumo,
    IRegistroDePedidosDeEmail pedidosDeEmail,
    IUnitOfWork unitOfWork,
    IOptions<ConfirmacaoDoEmailDaBancaOptions> opcoes,
    TimeProvider relogio)
{
    public async Task<IReadOnlyList<object>> EmitirAsync(
        PreenchimentoAbertoDaConvocacao aberto, CodigosDoEmailDaConvocacao codigos, Email endereco, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(aberto);
        ArgumentNullException.ThrowIfNull(codigos);
        ArgumentNullException.ThrowIfNull(endereco);
        await SubstituirOAnteriorAsync(codigos.Ultimo, cancellationToken).ConfigureAwait(false);
        EnviarEmail email = await GravarCodigoNovoAsync(aberto, codigos, endereco, cancellationToken).ConfigureAwait(false);

        // A conversão grava o pedido de e-mail na mesma transação do código.
        return await pedidosDeEmail.ConverterAsync([email], cancellationToken).ConfigureAwait(false);
    }

    private async Task<EnviarEmail> GravarCodigoNovoAsync(
        PreenchimentoAbertoDaConvocacao aberto, CodigosDoEmailDaConvocacao codigos, Email endereco, CancellationToken cancellationToken)
    {
        Guid id = Guid.CreateVersion7();
        string codigo = CodigoDeConfirmacao.Gerar();
        ConfirmacaoDoEmailDaBanca confirmacao = await GravarAsync(
            id, Pedido(aberto, codigos, endereco), codigo, cancellationToken).ConfigureAwait(false);

        return MensagemDoCodigoDoEmail.Para(confirmacao.PedidoDeEmailId, endereco, codigo,
            TimeZoneInfo.ConvertTime(confirmacao.VenceEm, aberto.Envio.Fuso));
    }

    private static PedidoDeCodigoDoEmail Pedido(
        PreenchimentoAbertoDaConvocacao aberto, CodigosDoEmailDaConvocacao codigos, Email endereco) =>
        new(aberto.Pedido.Inscricao.Id, aberto.Pedido.Convocacao.Convocacao.Id, codigos.ProximoNumero, endereco.Valor,
            Guid.CreateVersion7());

    private Task<int> SubstituirOAnteriorAsync(ConfirmacaoDoEmailDaBanca? anterior, CancellationToken cancellationToken)
    {
        if (anterior is null)
        {
            return Task.FromResult(0);
        }

        anterior.Substituir();
        return pedidosDeEmail.CancelarNaoIniciadosAsync([anterior.PedidoDeEmailId], cancellationToken);
    }

    private async Task<ConfirmacaoDoEmailDaBanca> GravarAsync(
        Guid id, PedidoDeCodigoDoEmail pedido, string codigo, CancellationToken cancellationToken)
    {
        byte[] codigoResumo = await resumo.ResumirAsync(id, codigo, cancellationToken).ConfigureAwait(false);
        ConfirmacaoDoEmailDaBanca confirmacao = ConfirmacaoDoEmailDaBanca.Pedir(
            id, pedido, codigoResumo, new(relogio.GetUtcNow(), opcoes.Value.Validade, opcoes.Value.Tentativas));
        await confirmacoes.AdicionarAsync(confirmacao, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return confirmacao;
    }
}
