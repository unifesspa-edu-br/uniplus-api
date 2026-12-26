namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Commands.Convocacoes;

using Domain.Errors;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Cronograma;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using Inscricoes;

using Kernel.Results;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>Encontra a chamada publicada e confere se a verificação pode ser feita.</summary>
public sealed class ChamadaAVerificar(IUnidadeDaFaseNaVersaoVigente fases, IChamadasPublicadasReader chamadas,
    IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs, TimeProvider relogio, RelogioDoEnvio relogioDoEnvio)
{
    public async Task<Result<ChamadaPublicadaView?>> ObterAsync(VerificarVinculoDosConvocadosCommand pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ChamadaPublicadaView? chamada = await AcharAsync(pedido, cancellationToken).ConfigureAwait(false);
        return chamada is null
            ? Result<ChamadaPublicadaView?>.Failure(new(ChamadaDoProcessoErrorCodes.NaoEncontrada, "Chamada não encontrada."))
            : await AdmitirAsync(pedido.ProcessoSeletivoId, chamada, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ChamadaPublicadaView?> AcharAsync(VerificarVinculoDosConvocadosCommand pedido, CancellationToken cancellationToken)
    {
        IReadOnlyList<FaseDaVersaoPublicada> doProcesso = await fases.DoProcessoAsync(pedido.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        string? chave = doProcesso.FirstOrDefault(fase => fase.Id == pedido.FaseId)?.Chave;
        IReadOnlyList<ChamadaPublicadaView> publicadas = await chamadas.DoProcessoAsync(pedido.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return publicadas.FirstOrDefault(item => item.ChamadaId == pedido.ChamadaId && chave is not null
            && string.Equals(item.FaseChave, chave, StringComparison.Ordinal) && !item.Excluida && item.PublicadaEm <= relogio.GetUtcNow());
    }

    private async Task<Result<ChamadaPublicadaView?>> AdmitirAsync(Guid processoId, ChamadaPublicadaView chamada, CancellationToken cancellationToken)
    {
        Result<bool> seAplica = await VinculoDosConvocados.SeAplicaAsync(processos, codecs, processoId, chamada, cancellationToken).ConfigureAwait(false);
        if (seAplica.IsFailure) return Result<ChamadaPublicadaView?>.Failure(seAplica.Error!);
        if (!seAplica.Value) return Result<ChamadaPublicadaView?>.Success(null);
        if (relogio.GetUtcNow() <= chamada.FimDoEnvio) return Result<ChamadaPublicadaView?>.Success(chamada);
        Result<EnvioDasRespostas> agora = relogioDoEnvio.Agora();
        if (agora.IsFailure) return Result<ChamadaPublicadaView?>.Failure(agora.Error!);
        DomainError? recusa = PrazosDeEnvioDosFormularios.RecusaDoEnvio(
            new JanelaDeTempo(chamada.InicioDoEnvio, chamada.FimDoEnvio), agora.Value!.Instante, agora.Value.Fuso);
        return recusa is null ? Result<ChamadaPublicadaView?>.Success(chamada) : Result<ChamadaPublicadaView?>.Failure(recusa);
    }
}
