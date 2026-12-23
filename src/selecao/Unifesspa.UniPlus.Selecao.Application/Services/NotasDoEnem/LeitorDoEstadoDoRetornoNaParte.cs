namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.Services;

/// <summary>
/// Lê o estado do arquivo de retorno na parte informada. A preparação o usa para somar a recusa do envio substituído às que já
/// encontrou; quem decide é o recebimento, que o lê de novo com o processo bloqueado.
/// </summary>
public sealed class LeitorDoEstadoDoRetornoNaParte(ILoteDeNotasDoEnemRepository lotes,
    IRecebimentoDeParteDoEnvioRepository recebimentos, IGeracaoDeEnvioAoInepRepository geracoes)
{
    public async Task<EstadoDoRetornoNaParte> LerAsync(EscopoDeNotasDoEnem escopo, ParteInformadaDoRetorno parte,
        string arquivoHash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(escopo);
        ArgumentNullException.ThrowIfNull(parte);
        LoteDeNotasDoEnem? lote = await lotes.ObterImportacaoDoMesmoArquivoAsync(escopo.ProcessoSeletivoId,
            escopo.EtapaProcessoId, escopo.EdicaoCodigo, arquivoHash, cancellationToken).ConfigureAwait(false);
        RecebimentoDeParteDoEnvio? recebimento = lote is null ? null : await recebimentos.ObterAsync(
            parte.EnvioId, parte.NumeroDaParte, lote.Id, cancellationToken).ConfigureAwait(false);
        Guid? atual = await geracoes.ObterIdDoEnvioAtualAsync(escopo.ProcessoSeletivoId, escopo.EtapaProcessoId,
            escopo.EdicaoCodigo, cancellationToken).ConfigureAwait(false);
        bool envioEhAtual = atual == parte.EnvioId;
        return new(lote, recebimento, DecisaoDoRecebimentoDoRetorno.Decidir(SituacaoDe(lote, recebimento), envioEhAtual), envioEhAtual);
    }

    private static SituacaoDoArquivoNaParte SituacaoDe(LoteDeNotasDoEnem? lote, RecebimentoDeParteDoEnvio? recebimento) =>
        lote is null ? SituacaoDoArquivoNaParte.NuncaImportado
            : recebimento is null ? SituacaoDoArquivoNaParte.ImportadoSemRecebimentoNaParte : SituacaoDoArquivoNaParte.JaRecebidoNaParte;
}
