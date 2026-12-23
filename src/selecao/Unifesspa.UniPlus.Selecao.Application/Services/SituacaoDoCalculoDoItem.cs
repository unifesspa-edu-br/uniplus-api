namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O item do edital cuja situação se pergunta, na versão e no instante em que se lê.</summary>
/// <param name="ProdutoId">Nulo quando o edital não prevê publicar o resultado, e então não há cálculo.</param>
internal sealed record ItemASituar(Guid ProcessoSeletivoId, Guid? ProdutoId, ConfiguracaoVigente Vigente, DateTimeOffset Instante);

/// <summary>Lê o que decide a situação do cálculo de um item do edital. As consultas que a mostram passam todas por aqui.</summary>
/// <remarks>Não autoriza e não trava: quem consulta chama no mesmo instante do banco.</remarks>
public sealed class SituacaoDoCalculoDoItem(LeituraDaOcorrenciaDoItem ocorrencias, ILeitorDoUltimoCalculoDaClassificacao ultimos,
    LeituraDaConfirmacaoAEsperaDoCalculo esperas, ComparacaoDoCalculoComOsDadosAtuais comparacao, ConferenciaDoCalculoDaClassificacao conferencia)
{
    /// <param name="jaConferido">
    /// As inscrições já conferidas por quem chama, para não relê-las; nulo para conferir aqui, só quando for preciso.
    /// </param>
    internal async Task<Result<SituacaoDecidida>> SituarAsync(
        ItemASituar item, CalculoConferido? jaConferido, CancellationToken cancellationToken)
    {
        Result<CalculoRegistrado> registrado = await LerRegistradoAsync(item, cancellationToken).ConfigureAwait(false);
        if (registrado.IsFailure) return Result<SituacaoDecidida>.Failure(registrado.Error!);
        CalculoRegistrado lido = registrado.Value!;
        Result<CalculoComparado> comparado = await CompararAsync(item, lido, jaConferido, cancellationToken).ConfigureAwait(false);
        return comparado.IsSuccess
            ? Result<SituacaoDecidida>.Success(DecisaoDaSituacaoDoCalculo.Decidir(
                lido.Ultimo, comparado.Value!, lido.AEspera?.ConfirmadaEm, item.Instante))
            : Result<SituacaoDecidida>.Failure(comparado.Error!);
    }

    private async Task<Result<CalculoRegistrado>> LerRegistradoAsync(ItemASituar item, CancellationToken cancellationToken)
    {
        if (item.ProdutoId is not { } produtoId) return Result<CalculoRegistrado>.Success(new(null, null));
        Result<OcorrenciaDoItemDoEdital> ocorrencia = await ocorrencias.LerAsync(
            item.ProcessoSeletivoId, produtoId, item.Vigente, cancellationToken).ConfigureAwait(false);
        if (ocorrencia.IsFailure) return Result<CalculoRegistrado>.Failure(ocorrencia.Error!);
        UltimoCalculoDaClassificacao? ultimo = await ultimos.LerAsync(ocorrencia.Value!, cancellationToken).ConfigureAwait(false);
        Result<ConfirmacaoDaImportacaoDasNotas?> aEspera = await esperas.ObterAsync(
            item.Vigente, produtoId, ocorrencia.Value!, ultimo, cancellationToken).ConfigureAwait(false);
        return aEspera.IsSuccess
            ? Result<CalculoRegistrado>.Success(new(ultimo, aEspera.Value))
            : Result<CalculoRegistrado>.Failure(aEspera.Error!);
    }

    // Com uma confirmação à espera do cálculo, só a conferência das inscrições diz se algo o impede.
    private async Task<Result<CalculoComparado>> CompararAsync(
        ItemASituar item, CalculoRegistrado registrado, CalculoConferido? jaConferido, CancellationToken cancellationToken)
    {
        if (registrado is { Ultimo: { } ultimo, AEspera: null } && jaConferido is null)
        {
            return await comparacao.CompararAsync(item.ProcessoSeletivoId, item.ProdutoId!.Value, item.Vigente, ultimo,
                item.Instante, cancellationToken).ConfigureAwait(false);
        }

        Result<CalculoConferido> conferido = jaConferido is not null
            ? Result<CalculoConferido>.Success(jaConferido)
            : await conferencia.ConferirAsync(
                item.ProcessoSeletivoId, item.ProdutoId, item.Vigente, item.Instante, cancellationToken).ConfigureAwait(false);
        if (conferido.IsFailure) return Result<CalculoComparado>.Failure(conferido.Error!);
        return Result<CalculoComparado>.Success(registrado.Ultimo is null
            ? new(null, conferido.Value!.Impedimentos(item.Vigente.Configuracao.Vagas))
            : ComparacaoDoCalculoComOsDadosAtuais.Comparar(registrado.Ultimo, item.Vigente, conferido.Value!));
    }

    private sealed record CalculoRegistrado(UltimoCalculoDaClassificacao? Ultimo, ConfirmacaoDaImportacaoDasNotas? AEspera);
}
