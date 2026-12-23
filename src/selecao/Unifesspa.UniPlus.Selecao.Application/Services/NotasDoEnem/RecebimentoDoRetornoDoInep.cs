namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Enums;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

public sealed class RecebimentoDoRetornoDoInep(ImportacaoDasNotasDoEnem importacao,
    LeitorDoEstadoDoRetornoNaParte leitorDoEstado, ResolvedorDoEscopoDeNotasDoEnem escopos,
    IResolvedorFusoInstitucional fuso, RegistroDoRecebimentoDoRetorno registro)
{
    public async Task<Result<DesfechoDoRecebimento>> ConcluirAsync(ImportarNotasDoEnemCommand command,
        ImportacaoDeNotasPreparada preparada, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(preparada);
        DateTimeOffset agora = registro.Agora;
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(
            command.ProcessoSeletivoId, command.EtapaProcessoId, command.Edicao,
            command.AtoAutorizado.VersaoConfiguracaoId, exigeNotaDoEnem: true, cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure)
        {
            return Result<DesfechoDoRecebimento>.ValidationFailure(escopo.Errors);
        }
        return await DecidirAsync(escopo.Value!, preparada, command.AtoAutorizado.Fase.FaseId, agora, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DesfechoDoRecebimento>> DecidirAsync(EscopoDeNotasDoEnem escopo,
        ImportacaoDeNotasPreparada preparada, Guid faseId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        EstadoDoRetornoNaParte estado = await leitorDoEstado.LerAsync(escopo, preparada.Parte, preparada.ArquivoHash, cancellationToken).ConfigureAwait(false);
        List<FieldError> recusas = ConferirRecusas(escopo, faseId, agora, estado);
        return recusas.Count > 0 ? Result<DesfechoDoRecebimento>.ValidationFailure(recusas)
            : await RegistrarAsync(escopo, preparada, agora, estado, cancellationToken).ConfigureAwait(false);
    }

    private List<FieldError> ConferirRecusas(EscopoDeNotasDoEnem escopo, Guid faseId, DateTimeOffset agora, EstadoDoRetornoNaParte estado)
    {
        List<FieldError> recusas = [];
        if (ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(escopo, faseId, agora) is { } periodo)
            recusas.Add(new FieldError(null, periodo));
        if (ResolvedorDoEscopoDeNotasDoEnem.ConferirInscricoesEncerradas(escopo, agora, fuso) is { } encerramento)
        {
            recusas.Add(new FieldError(null, encerramento));
        }
        if (estado.RecusaDoEnvioSubstituido is { } envioSubstituido)
        {
            recusas.Add(new FieldError(null, envioSubstituido));
        }
        return recusas;
    }

    private async Task<Result<DesfechoDoRecebimento>> RegistrarAsync(EscopoDeNotasDoEnem escopo,
        ImportacaoDeNotasPreparada preparada, DateTimeOffset agora, EstadoDoRetornoNaParte estado, CancellationToken cancellationToken)
    {
        LoteDeNotasDoEnem? lote = estado.Lote;
        if (estado.Efeito == EfeitoDoRecebimentoDoRetorno.RegistrarLoteERecebimento)
        {
            Result<LoteDeNotasDoEnem> novo = await importacao.RegistrarAsync(escopo, preparada, agora, cancellationToken).ConfigureAwait(false);
            if (novo.IsFailure) return Result<DesfechoDoRecebimento>.ValidationFailure(novo.Errors);
            lote = novo.Value!;
        }
        if (estado.Efeito != EfeitoDoRecebimentoDoRetorno.SemEfeito)
        {
            RecebimentoDeParteDoEnvio recebimento = await registro.RegistrarAsync(preparada, lote!, agora, cancellationToken).ConfigureAwait(false);
            estado = estado with { Recebimento = recebimento };
        }
        return Result<DesfechoDoRecebimento>.Success(new(lote!, estado.Recebimento, estado.Efeito) { DoUltimoEnvio = estado.DoUltimoEnvio });
    }
}
