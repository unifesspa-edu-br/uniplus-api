namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Decide o acesso, lê a inscrição no mesmo instante, registra o acesso a ela e só então decifra o texto do parecer.</summary>
internal sealed class ReleituraDoParecer(AberturaDaConsulta abertura, InscricoesDaBancaNoCalculo inscricoes, DetalheDasInscricoesDaBanca detalhes,
    IPareceresDaClassificacaoRepository pareceres, ProjetorDosPareceres projetor, ILeituraNoMesmoInstante leitura,
    ICifradorDeTextoSensivel cifrador) : IReleituraDoParecer
{
    public async Task<Result<ParecerRelidoDto>> RelerAsync(PedidoDeReleitura pedido, CancellationToken ct)
    {
        Result<DecisaoPermitida> permitida = await projetor.DecidirReleituraAsync(pedido.ProcessoSeletivoId, pedido.Ato, ct).ConfigureAwait(false);
        if (permitida.IsFailure) return Result<ParecerRelidoDto>.Failure(permitida.Error!);
        Result<ParecerLido> lido = await leitura.LerAsync(cancelamento => LerAsync(pedido, cancelamento), ct).ConfigureAwait(false);
        if (lido.IsFailure) return Result<ParecerRelidoDto>.ValidationFailure(lido.Errors);
        // O acesso fica registrado antes de o texto ser decifrado: se o registro falhar, nada é lido.
        await projetor.RegistrarAsync(permitida.Value!, [lido.Value!.Linha], ct).ConfigureAwait(false);
        string? texto = lido.Value.Texto is { } cifrado
            ? (await cifrador.DecifrarAsync(cifrado, ct).ConfigureAwait(false)).ParaTexto()
            : null;
        return Result<ParecerRelidoDto>.Success(ParecerRelidoDto.De(lido.Value.Inscricao, texto));
    }

    /// <returns>A inscrição fora do alcance da banca, ou com parecer de outra banca, é tratada como inexistente.</returns>
    private async Task<Result<ParecerLido>> LerAsync(PedidoDeReleitura pedido, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> edital = await abertura.EditalAsync(pedido.ProcessoSeletivoId, pedido.Ato, ct).ConfigureAwait(false);
        if (edital.IsFailure) return Result<ParecerLido>.Failure(edital.Error!);
        Result<CalculoDaClassificacao> calculo = await abertura.CalculoAsync(
            pedido.ProcessoSeletivoId, pedido.Ato, pedido.CalculoId, edital.Value!, ct).ConfigureAwait(false);
        if (calculo.IsFailure) return Result<ParecerLido>.ValidationFailure(calculo.Errors);
        LinhaDoParecer? linha = await inscricoes.ObterAsync(
            calculo.Value!, pedido.Ato, edital.Value!, pedido.InscricaoId, ct).ConfigureAwait(false);
        ParecerDaClassificacao? parecer = linha?.Parecer is null ? null : await ParecerAsync(calculo.Value!, pedido.InscricaoId, ct).ConfigureAwait(false);
        if (linha is null || (parecer is not null && parecer.BancaId != pedido.Ato.Vinculos.BancaId))
            return Result<ParecerLido>.Failure(AcessoAoProcesso.NaoEncontrado());
        IReadOnlyList<InscricaoComParecerDto> detalhada = await detalhes.DetalharAsync(
            calculo.Value!, [linha], pedido.Ato.Vinculos.BancaId, ct).ConfigureAwait(false);
        return Result<ParecerLido>.Success(new(linha, detalhada.Single(), parecer?.TextoComplementar));
    }

    private async Task<ParecerDaClassificacao> ParecerAsync(CalculoDaClassificacao calculo, Guid inscricaoId, CancellationToken ct) =>
        (await pareceres.ObterVigentesAsync(calculo.OcorrenciaDoItem(), [inscricaoId], ct).ConfigureAwait(false))[inscricaoId].Parecer;
}
