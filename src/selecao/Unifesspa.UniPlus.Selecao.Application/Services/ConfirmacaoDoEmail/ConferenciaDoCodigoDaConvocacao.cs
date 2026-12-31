namespace Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;

using System.Globalization;

using Abstractions;

using Convocacoes;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Confirmacao;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

public enum ResultadoDaConfirmacaoDoEmail
{
    ConfirmadoAgora,
    JaConfirmado,
}

/// <summary>
/// Confere o código digitado contra o último pedido. A tentativa errada é gravada mesmo com a recusa; fora do
/// prazo do formulário, nenhuma tentativa é gasta.
/// </summary>
public sealed class ConferenciaDoCodigoDaConvocacao(
    AberturaDoPreenchimentoDaConvocacao abertura,
    IConfirmacaoDoEmailDaBancaRepository confirmacoes,
    ITravaDaInscricao trava,
    IResumoDoCodigoDoEmail resumo,
    IUnitOfWork unitOfWork,
    TimeProvider relogio)
{
    public async Task<Result<ResultadoDaConfirmacaoDoEmail>> ConferirAsync(
        FormularioDeUmaConvocacao pedido, string? codigo, IUserContext userContext, CancellationToken cancellationToken)
    {
        Result<PreenchimentoAbertoDaConvocacao> aberto = await abertura.AbrirAsync(pedido, userContext, cancellationToken).ConfigureAwait(false);
        if (aberto.IsFailure)
        {
            return Result<ResultadoDaConfirmacaoDoEmail>.ValidationFailure(aberto.Errors);
        }

        IReadOnlyList<FieldError> recusas = Recusas(aberto.Value!);

        return recusas.Count > 0
            ? Result<ResultadoDaConfirmacaoDoEmail>.ValidationFailure(recusas)
            : await ConferirOUltimoAsync(aberto.Value!, codigo?.Trim(), cancellationToken).ConfigureAwait(false);
    }

    private static IReadOnlyList<FieldError> Recusas(PreenchimentoAbertoDaConvocacao aberto) =>
        LeituraDaConfirmacaoDoEmail.PedeOEndereco(aberto.Pedido)
            ? aberto.Preenchimento.RecusasDoMomentoDoEnvio(aberto.Momento)
            : [.. aberto.Preenchimento.RecusasDoMomentoDoEnvio(aberto.Momento), AcessoAoCodigoDoEmail.CampoNaoPedido()];

    private async Task<Result<ResultadoDaConfirmacaoDoEmail>> ConferirOUltimoAsync(
        PreenchimentoAbertoDaConvocacao aberto, string? codigo, CancellationToken cancellationToken)
    {
        await trava.TravarAsync(aberto.Pedido.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        CodigosDoEmailDaConvocacao codigos = new(await confirmacoes
            .ListarDaConvocacaoAsync(aberto.Pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false));

        return codigos.Ultimo is { } ultimo
            ? await ConferirAsync(ultimo, codigo, cancellationToken).ConfigureAwait(false)
            : Recusa(ConfirmacaoDoEmailErrorCodes.CodigoVencido, "Não há código em aberto. Peça um novo código.");
    }

    private async Task<Result<ResultadoDaConfirmacaoDoEmail>> ConferirAsync(ConfirmacaoDoEmailDaBanca ultimo, string? codigo, CancellationToken cancellationToken)
    {
        if (ultimo.ConfirmadoEm is not null)
        {
            return Result<ResultadoDaConfirmacaoDoEmail>.Success(ResultadoDaConfirmacaoDoEmail.JaConfirmado);
        }

        return CodigoDeConfirmacao.TemAForma(codigo)
            ? await ConferirDigitadoAsync(ultimo, codigo!, cancellationToken).ConfigureAwait(false)
            : SemGastarTentativa(ultimo);
    }

    private async Task<Result<ResultadoDaConfirmacaoDoEmail>> ConferirDigitadoAsync(ConfirmacaoDoEmailDaBanca ultimo, string codigo, CancellationToken cancellationToken)
    {
        byte[] digitado = await resumo.ResumirAsync(ultimo.Id, codigo, cancellationToken).ConfigureAwait(false);
        SituacaoDoCodigoDigitado situacao = ultimo.Conferir(digitado, relogio.GetUtcNow());
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return Resposta(situacao, ultimo);
    }

    // O texto que não tem a forma do código não gasta tentativa; o código vencido ou esgotado se diz antes.
    private Result<ResultadoDaConfirmacaoDoEmail> SemGastarTentativa(ConfirmacaoDoEmailDaBanca ultimo) =>
        ultimo.SemTentativaPossivel(relogio.GetUtcNow()) is { } impedimento ? Resposta(impedimento, ultimo) : Incorreto(ultimo);

    private static Result<ResultadoDaConfirmacaoDoEmail> Resposta(SituacaoDoCodigoDigitado situacao, ConfirmacaoDoEmailDaBanca ultimo) => situacao switch
    {
        SituacaoDoCodigoDigitado.Confirmado => Result<ResultadoDaConfirmacaoDoEmail>.Success(ResultadoDaConfirmacaoDoEmail.ConfirmadoAgora),
        SituacaoDoCodigoDigitado.Vencido => Recusa(ConfirmacaoDoEmailErrorCodes.CodigoVencido, "O código venceu. Peça um novo código."),
        SituacaoDoCodigoDigitado.TentativasEsgotadas => Recusa(
            ConfirmacaoDoEmailErrorCodes.TentativasEsgotadas, "As tentativas deste código acabaram. Peça um novo código."),
        _ => Incorreto(ultimo),
    };

    private static Result<ResultadoDaConfirmacaoDoEmail> Incorreto(ConfirmacaoDoEmailDaBanca ultimo) => Recusa(
        ConfirmacaoDoEmailErrorCodes.CodigoIncorreto,
        ultimo.TentativasRestantes == 1
            ? "Código incorreto. Resta 1 tentativa."
            : string.Create(CultureInfo.InvariantCulture, $"Código incorreto. Restam {ultimo.TentativasRestantes} tentativas."));

    private static Result<ResultadoDaConfirmacaoDoEmail> Recusa(string codigo, string mensagem) =>
        Result<ResultadoDaConfirmacaoDoEmail>.Failure(new DomainError(codigo, mensagem));
}
