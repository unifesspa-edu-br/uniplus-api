namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.Interfaces;
using Domain.Services;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

public sealed class RecebimentoDoRetornoDoInep(ImportacaoDasNotasDoEnem importacao,
    ILoteDeNotasDoEnemRepository lotes, IRecebimentoDeParteDoEnvioRepository recebimentos,
    IGeracaoDeEnvioAoInepRepository geracoes, ResolvedorDoEscopoDeNotasDoEnem escopos,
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
        LoteDeNotasDoEnem? lote = await lotes.ObterImportacaoDoMesmoArquivoAsync(escopo.ProcessoSeletivoId,
            escopo.EtapaProcessoId, escopo.EdicaoCodigo, preparada.ArquivoHash, cancellationToken).ConfigureAwait(false);
        RecebimentoDeParteDoEnvio? recebimento = lote is null ? null : await recebimentos.ObterAsync(
            preparada.Parte.EnvioId, preparada.Parte.NumeroDaParte, lote.Id, cancellationToken).ConfigureAwait(false);
        Guid? atual = await geracoes.ObterIdDoEnvioAtualAsync(escopo.ProcessoSeletivoId, escopo.EtapaProcessoId,
            escopo.EdicaoCodigo, cancellationToken).ConfigureAwait(false);
        bool envioEhAtual = atual == preparada.Parte.EnvioId;
        SituacaoDoArquivoNaParte situacao = lote is null ? SituacaoDoArquivoNaParte.NuncaImportado
            : recebimento is null ? SituacaoDoArquivoNaParte.ImportadoSemRecebimentoNaParte : SituacaoDoArquivoNaParte.JaRecebidoNaParte;
        EfeitoDoRecebimentoDoRetorno efeito = DecisaoDoRecebimentoDoRetorno.Decidir(situacao, envioEhAtual);
        List<FieldError> recusas = ConferirRecusas(escopo, faseId, agora, efeito);
        EstadoDoRetorno estado = new(lote, recebimento, efeito, envioEhAtual);
        return recusas.Count > 0 ? Result<DesfechoDoRecebimento>.ValidationFailure(recusas)
            : await RegistrarAsync(escopo, preparada, agora, estado, cancellationToken).ConfigureAwait(false);
    }

    private List<FieldError> ConferirRecusas(EscopoDeNotasDoEnem escopo, Guid faseId, DateTimeOffset agora, EfeitoDoRecebimentoDoRetorno efeito)
    {
        List<FieldError> recusas = [];
        if (ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(escopo, faseId, agora) is { } periodo)
            recusas.Add(new FieldError(null, periodo));
        if (ResolvedorDoEscopoDeNotasDoEnem.ConferirInscricoesEncerradas(escopo, agora, fuso) is { } encerramento)
        {
            recusas.Add(new FieldError(null, encerramento));
        }
        if (efeito == EfeitoDoRecebimentoDoRetorno.RecusarEnvioSuperado)
        {
            recusas.Add(new FieldError(null, new DomainError(NotasDoEnemErrorCodes.RetornoDeEnvioSuperado,
                "O envio informado foi substituído por um envio mais recente. Importe o retorno do envio atual.")));
        }
        return recusas;
    }

    private async Task<Result<DesfechoDoRecebimento>> RegistrarAsync(EscopoDeNotasDoEnem escopo,
        ImportacaoDeNotasPreparada preparada, DateTimeOffset agora, EstadoDoRetorno estado, CancellationToken cancellationToken)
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

    private sealed record EstadoDoRetorno(LoteDeNotasDoEnem? Lote, RecebimentoDeParteDoEnvio? Recebimento,
        EfeitoDoRecebimentoDoRetorno Efeito, bool DoUltimoEnvio);

}
