namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.Interfaces;
using Domain.Services;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

public sealed partial class RecebimentoDoRetornoDoInep(ImportacaoDasNotasDoEnem importacao,
    ILoteDeNotasDoEnemRepository lotes, IRecebimentoDeParteDoEnvioRepository recebimentos,
    IGeracaoDeEnvioAoInepRepository geracoes, IUserContext usuario, ILogger<RecebimentoDoRetornoDoInep> logger)
{
    public async Task<Result<DesfechoDoRecebimento>> ConcluirAsync(ImportarNotasDoEnemCommand command,
        ImportacaoDeNotasPreparada preparada, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(preparada);
        Result<EscopoDeNotasDoEnem> escopo = await importacao.ResolverEscopoAsync(command, cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure)
        {
            return Result<DesfechoDoRecebimento>.ValidationFailure(escopo.Errors);
        }
        return await DecidirAsync(escopo.Value!, preparada, agora, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DesfechoDoRecebimento>> DecidirAsync(EscopoDeNotasDoEnem escopo,
        ImportacaoDeNotasPreparada preparada, DateTimeOffset agora, CancellationToken cancellationToken)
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
        List<FieldError> recusas = ConferirRecusas(escopo, agora, efeito);
        EstadoDoRetorno estado = new(lote, recebimento, efeito, envioEhAtual);
        return recusas.Count > 0 ? Result<DesfechoDoRecebimento>.ValidationFailure(recusas)
            : await RegistrarAsync(escopo, preparada, agora, estado, cancellationToken).ConfigureAwait(false);
    }

    private List<FieldError> ConferirRecusas(EscopoDeNotasDoEnem escopo, DateTimeOffset agora, EfeitoDoRecebimentoDoRetorno efeito)
    {
        List<FieldError> recusas = [];
        if (importacao.ConferirInscricoes(escopo, agora) is { } encerramento)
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
            RecebimentoDeParteDoEnvio recebimento = await RegistrarRecebimentoAsync(preparada, lote!, agora, cancellationToken).ConfigureAwait(false);
            estado = estado with { Recebimento = recebimento };
        }
        return Result<DesfechoDoRecebimento>.Success(new(lote!, estado.Recebimento, estado.Efeito) { DoUltimoEnvio = estado.DoUltimoEnvio });
    }

    private async Task<RecebimentoDeParteDoEnvio> RegistrarRecebimentoAsync(
        ImportacaoDeNotasPreparada preparada, LoteDeNotasDoEnem lote, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        RecebimentoDeParteDoEnvio recebimento = RecebimentoDeParteDoEnvio.Registrar(preparada.Parte.EnvioId,
            preparada.Parte.NumeroDaParte, lote.Id, new(usuario.UserId ?? string.Empty, usuario.NomeCompleto, agora));
        await recebimentos.AdicionarAsync(recebimento, cancellationToken).ConfigureAwait(false);
        return recebimento;
    }

    public Result<ImportacaoDeNotasDto> Responder(DesfechoDoRecebimento desfecho)
    {
        ArgumentNullException.ThrowIfNull(desfecho);
        bool criado = desfecho.Efeito is EfeitoDoRecebimentoDoRetorno.RegistrarSoORecebimento or EfeitoDoRecebimentoDoRetorno.RegistrarLoteERecebimento;
        RecebimentoDeParteDoEnvio recebimento = desfecho.Recebimento!;
        LogImportacao(desfecho.Lote.Id, desfecho.Lote.ProcessoSeletivoId,
            desfecho.Efeito == EfeitoDoRecebimentoDoRetorno.RegistrarLoteERecebimento ? desfecho.Lote.TotalDeInscritosAtualizados : 0);
        return Result<ImportacaoDeNotasDto>.Success(new(desfecho.Lote.Id, desfecho.Lote.TotalDeInscritosAtualizados, criado,
            new(recebimento.Id, recebimento.GeracaoDeEnvioId, recebimento.NumeroDaParte, criado, desfecho.DoUltimoEnvio)));
    }
    private sealed record EstadoDoRetorno(LoteDeNotasDoEnem? Lote, RecebimentoDeParteDoEnvio? Recebimento,
        EfeitoDoRecebimentoDoRetorno Efeito, bool DoUltimoEnvio);

    [LoggerMessage(Level = LogLevel.Information, Message = "Importação {LoteId} de notas do ENEM no processo {ProcessoId}: {PessoasAtualizadas} pessoas atualizadas")]
    private partial void LogImportacao(Guid loteId, Guid processoId, int pessoasAtualizadas);
}
