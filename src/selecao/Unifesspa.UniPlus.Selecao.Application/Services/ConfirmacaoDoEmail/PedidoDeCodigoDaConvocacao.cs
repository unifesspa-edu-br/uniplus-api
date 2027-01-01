namespace Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;

using Abstractions;

using Convocacoes;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Domain.ValueObjects;
using Kernel.Results;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Confirmacao;
using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// Envia um código ao endereço informado. As recusas vão nesta ordem: o prazo e o endereço; o campo no formulário; o endereço
/// já confirmado, que não envia nada; a confirmação indisponível no ambiente; o intervalo e o limite.
/// </summary>
public sealed class PedidoDeCodigoDaConvocacao(
    AberturaDoPreenchimentoDaConvocacao abertura,
    IConfirmacaoDoEmailDaBancaRepository confirmacoes,
    ITravaDaInscricao trava,
    EmissaoDoCodigoDoEmail emissao,
    IOptions<ConfirmacaoDoEmailDaBancaOptions> opcoes,
    TimeProvider relogio)
{
    public async Task<Result<IReadOnlyList<object>>> PedirAsync(
        FormularioDeUmaConvocacao pedido, string? endereco, IUserContext userContext, CancellationToken cancellationToken)
    {
        Result<PreenchimentoAbertoDaConvocacao> aberto = await abertura.AbrirAsync(pedido, userContext, cancellationToken).ConfigureAwait(false);
        if (aberto.IsFailure)
        {
            return Result<IReadOnlyList<object>>.ValidationFailure(aberto.Errors);
        }

        Email? lido = EnderecoDoGmail.Ler(endereco);
        List<FieldError> recusas = Recusas(aberto.Value!, lido);

        return recusas.Count > 0
            ? Result<IReadOnlyList<object>>.ValidationFailure(recusas)
            : await EnviarAsync(aberto.Value!, lido!, cancellationToken).ConfigureAwait(false);
    }

    private static List<FieldError> Recusas(PreenchimentoAbertoDaConvocacao aberto, Email? endereco)
    {
        List<FieldError> recusas = [.. aberto.Preenchimento.RecusasDoMomentoDoEnvio(aberto.Momento)];
        if (!LeituraDaConfirmacaoDoEmail.PedeOEndereco(aberto.Pedido))
        {
            recusas.Add(AcessoAoCodigoDoEmail.CampoNaoPedido());
        }
        else if (endereco is null)
        {
            recusas.Add(new FieldError(EnderecoDoGmail.CodigoDoDado, RecusaDaResposta.EnderecoForaDoGmail()));
        }

        return recusas;
    }

    private async Task<Result<IReadOnlyList<object>>> EnviarAsync(
        PreenchimentoAbertoDaConvocacao aberto, Email endereco, CancellationToken cancellationToken)
    {
        await trava.TravarAsync(aberto.Pedido.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        CodigosDoEmailDaConvocacao codigos = new(await confirmacoes
            .ListarDaConvocacaoAsync(aberto.Pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false));
        if (codigos.EstaConfirmado(endereco.Valor))
        {
            return Result<IReadOnlyList<object>>.Success([]);
        }

        return await EmitirDentroDoLimiteAsync(aberto, codigos, endereco, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<object>>> EmitirDentroDoLimiteAsync(
        PreenchimentoAbertoDaConvocacao aberto, CodigosDoEmailDaConvocacao codigos, Email endereco,
        CancellationToken cancellationToken)
    {
        if (opcoes.Value.Pedido() == PedidoDeConfirmacaoDoEmail.Indisponivel)
        {
            return Result<IReadOnlyList<object>>.Failure(new DomainError(
                ConfirmacaoDoEmailErrorCodes.Indisponivel,
                "A confirmação do endereço está indisponível no momento. Você pode salvar e enviar o formulário sem ela."));
        }

        if (RecusaDoIntervaloELimite(codigos) is { } recusa)
        {
            return Result<IReadOnlyList<object>>.ValidationFailure([recusa]);
        }

        return Result<IReadOnlyList<object>>.Success(
            await emissao.EmitirAsync(aberto, codigos, endereco, cancellationToken).ConfigureAwait(false));
    }

    // O intervalo e o limite são recusa esperada: saem no Result, com o prazo no FieldError para o 429 com Retry-After.
    private FieldError? RecusaDoIntervaloELimite(CodigosDoEmailDaConvocacao codigos)
    {
        DateTimeOffset agora = relogio.GetUtcNow();
        return codigos.ProximoPedidoAPartirDe(agora, opcoes.Value.Intervalo, opcoes.Value.LimiteEm24Horas) is { } liberacao
            ? new FieldError(null, ConfirmacaoDoEmailErrors.AguardeParaNovoCodigo(), TempoRestante: liberacao - agora)
            : null;
    }
}
