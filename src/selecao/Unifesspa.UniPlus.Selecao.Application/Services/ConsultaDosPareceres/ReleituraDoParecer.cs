namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Decide o acesso, lê a inscrição no mesmo instante, registra o acesso a ela e só então decifra o texto do parecer e o nome.</summary>
internal sealed class ReleituraDoParecer(AberturaDaConsulta abertura, InscricoesDaBancaNoCalculo inscricoes, DetalheDasInscricoesDaBanca detalhes,
    IPareceresDaClassificacaoRepository pareceres, ProjetorDosPareceres projetor, ILeituraNoMesmoInstante leitura,
    ICifradorDeTextoSensivel cifrador) : IReleituraDoParecer
{
    public async Task<Result<ParecerRelidoDto>> RelerAsync(PedidoDeReleitura pedido, CancellationToken ct)
    {
        Result<DecisoesDaProjecao> decisoes = await projetor.DecidirAsync(pedido.ProcessoSeletivoId, pedido.Ato, ct).ConfigureAwait(false);
        if (decisoes.IsFailure) return Result<ParecerRelidoDto>.Failure(decisoes.Error!);
        Result<ParecerLido> lido = await leitura.LerAsync(cancelamento => LerAsync(pedido, decisoes.Value!, cancelamento), ct).ConfigureAwait(false);
        if (lido.IsFailure) return Result<ParecerRelidoDto>.ValidationFailure(lido.Errors);
        // O acesso fica registrado antes de o texto e o nome serem decifrados: se o registro falhar, nada é lido.
        await projetor.RegistrarAsync(decisoes.Value!, [lido.Value!.Linha], ct).ConfigureAwait(false);
        return Result<ParecerRelidoDto>.Success(await DecifrarAsync(pedido.ProcessoSeletivoId, lido.Value, decisoes.Value!, ct).ConfigureAwait(false));
    }

    private async Task<ParecerRelidoDto> DecifrarAsync(Guid processoId, ParecerLido lido, DecisoesDaProjecao decisoes, CancellationToken ct)
    {
        string? texto = lido.Texto is { } cifrado
            ? (await cifrador.DecifrarAsync(cifrado, ct).ConfigureAwait(false)).ParaTexto()
            : null;
        IReadOnlyList<InscricaoComParecerDto> nomeadas = await projetor.NomearAsync(processoId, [lido.Inscricao], decisoes, ct).ConfigureAwait(false);
        return ParecerRelidoDto.De(nomeadas.Single(), texto);
    }

    /// <returns>A inscrição fora do alcance da banca é tratada como inexistente.</returns>
    private async Task<Result<ParecerLido>> LerAsync(PedidoDeReleitura pedido, DecisoesDaProjecao decisoes, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> edital = await abertura.EditalAsync(pedido.ProcessoSeletivoId, pedido.Ato, ct).ConfigureAwait(false);
        if (edital.IsFailure) return Result<ParecerLido>.Failure(edital.Error!);
        Result<CalculoDaClassificacao> calculo = await abertura.CalculoAsync(
            pedido.ProcessoSeletivoId, pedido.Ato, pedido.CalculoId, edital.Value!, ct).ConfigureAwait(false);
        if (calculo.IsFailure) return Result<ParecerLido>.ValidationFailure(calculo.Errors);
        LinhaDoParecer? linha = await inscricoes.ObterAsync(
            calculo.Value!, pedido.Ato, edital.Value!, pedido.InscricaoId, ct).ConfigureAwait(false);
        if (linha is null) return Result<ParecerLido>.Failure(AcessoAoProcesso.NaoEncontrado());
        ParecerDaClassificacao? parecer = linha.Parecer is null ? null : await ParecerAsync(calculo.Value!, pedido.InscricaoId, ct).ConfigureAwait(false);
        InscricaoComParecerDto detalhada = await detalhes.DetalharUmaAsync(calculo.Value!, linha, decisoes, ct).ConfigureAwait(false);
        return Result<ParecerLido>.Success(new(linha, detalhada, parecer?.TextoComplementar));
    }

    private async Task<ParecerDaClassificacao> ParecerAsync(CalculoDaClassificacao calculo, Guid inscricaoId, CancellationToken ct) =>
        (await pareceres.ObterVigentesAsync(calculo.OcorrenciaDoItem(), [inscricaoId], ct).ConfigureAwait(false))[inscricaoId].Parecer;
}
