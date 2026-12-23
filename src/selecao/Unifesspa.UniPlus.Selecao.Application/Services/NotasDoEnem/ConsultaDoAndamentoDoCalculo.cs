namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Diz só se o cálculo que a confirmação iniciou ainda está em andamento, sem reler nenhuma inscrição.</summary>
public sealed class ConsultaDoAndamentoDoCalculo(ConfiguracaoVigenteDoProcesso configuracoes, LeituraDaOcorrenciaDoItem ocorrencias,
    ILeitorDoUltimoCalculoDaClassificacao ultimos, LeituraDaConfirmacaoAEsperaDoCalculo esperas, ILeituraNoMesmoInstante leitura,
    TimeProvider relogio)
{
    internal Task<Result<AndamentoDoCalculoDaClassificacaoDto>> ObterAsync(
        ObterAndamentoDoCalculoDaClassificacaoQuery query, CancellationToken cancellationToken) =>
        leitura.LerAsync(async cancelamento =>
        {
            DateTimeOffset instante = relogio.GetUtcNow();
            Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(query.ProcessoSeletivoId, instante, cancelamento).ConfigureAwait(false);
            if (vigente.IsFailure) return Result<AndamentoDoCalculoDaClassificacaoDto>.Failure(vigente.Error!);
            if (query.AtoAutorizado.RecusaPorConfiguracaoAlterada(vigente.Value!.VersaoConfiguracaoId) is { } mudou)
                return Result<AndamentoDoCalculoDaClassificacaoDto>.Failure(mudou);
            return await EmAndamentoAsync(query, vigente.Value, instante, cancelamento).ConfigureAwait(false);
        }, cancellationToken);

    private async Task<Result<AndamentoDoCalculoDaClassificacaoDto>> EmAndamentoAsync(ObterAndamentoDoCalculoDaClassificacaoQuery query,
        ConfiguracaoVigente vigente, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (PublicacaoDoResultadoDaClassificacao.ItemDoPrimeiroResultado(vigente.Configuracao) is not { } produtoId)
            return Result<AndamentoDoCalculoDaClassificacaoDto>.Success(new(false, instante));
        Result<ConfirmacaoDaImportacaoDasNotas?> confirmacao = await LerAEsperaAsync(
            query.ProcessoSeletivoId, produtoId, vigente, cancellationToken).ConfigureAwait(false);
        if (confirmacao.IsFailure) return Result<AndamentoDoCalculoDaClassificacaoDto>.Failure(confirmacao.Error!);
        bool emAndamento = confirmacao.Value is { } aEspera && aEspera.EtapaProcessoId == query.EtapaProcessoId
            && PrazoDoCalculoAposAConfirmacao.AindaCorre(aEspera.ConfirmadaEm, instante);
        return Result<AndamentoDoCalculoDaClassificacaoDto>.Success(new(emAndamento, instante));
    }

    private async Task<Result<ConfirmacaoDaImportacaoDasNotas?>> LerAEsperaAsync(
        Guid processoSeletivoId, Guid produtoId, ConfiguracaoVigente vigente, CancellationToken cancellationToken)
    {
        Result<OcorrenciaDoItemDoEdital> item = await ocorrencias.LerAsync(
            processoSeletivoId, produtoId, vigente, cancellationToken).ConfigureAwait(false);
        if (item.IsFailure) return Result<ConfirmacaoDaImportacaoDasNotas?>.Failure(item.Error!);
        UltimoCalculoDaClassificacao? ultimo = await ultimos.LerAsync(item.Value!, cancellationToken).ConfigureAwait(false);
        return await esperas.ObterAsync(vigente, produtoId, item.Value!, ultimo, cancellationToken).ConfigureAwait(false);
    }
}
