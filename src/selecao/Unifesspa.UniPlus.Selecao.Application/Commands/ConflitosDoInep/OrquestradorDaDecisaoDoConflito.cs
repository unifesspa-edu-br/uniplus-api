namespace Unifesspa.UniPlus.Selecao.Application.Commands.ConflitosDoInep;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConflitosDoInep;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class OrquestradorDaDecisaoDoConflito(ResolvedorDoEscopoDeNotasDoEnem escopos,
    ILeitorDosConflitosDoRetornoDoInep leitor, IDecisoesDoConflitoDoInepRepository decisoes,
    GravacaoDaDecisaoDoConflito gravacao, IUnitOfWork unitOfWork, TimeProvider relogio, IVerificadorDeAcesso verificador)
{
    public async Task<Result<DecisaoVigenteDoConflitoDto>> DecidirAsync(DecidirConflitoDoRetornoDoInepCommand command,
        Result<TextoSensivel> justificativa, TextoSensivel? textoParaComparacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(justificativa);
        (Result<EscopoDeNotasDoEnem> escopo, EscopoDaEtapaDoEnem? etapa) = await escopos.ResolverComEtapaAsync(command.ProcessoSeletivoId, command.EtapaProcessoId,
            command.Edicao, command.AtoAutorizado.VersaoConfiguracaoId, exigeNotaDoEnem: true, cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure && InterrompePorEscopo(escopo.Error!))
            return Result<DecisaoVigenteDoConflitoDto>.ValidationFailure(escopo.Errors);
        List<FieldError> recusas = [.. justificativa.Errors, .. escopo.Errors];
        DateTimeOffset instante = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        AdicionarRecusaDoPeriodo(command, etapa, instante, recusas);
        return await ConferirEGravarAsync(command, justificativa, escopo, recusas, instante, textoParaComparacao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DecisaoVigenteDoConflitoDto>> ConferirEGravarAsync(DecidirConflitoDoRetornoDoInepCommand command,
        Result<TextoSensivel> justificativa, Result<EscopoDeNotasDoEnem> escopo, List<FieldError> recusas, DateTimeOffset instante, TextoSensivel? textoParaComparacao, CancellationToken cancellationToken)
    {
        if (!await DesignacaoSobTrava.ConferirAsync(verificador, command.AtoAutorizado, command.ProcessoSeletivoId,
            PermissaoSelecao.NotasEnemResolverConflito.Requisito, cancellationToken).ConfigureAwait(false))
            return Result<DecisaoVigenteDoConflitoDto>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
        ConflitoDoRetornoDoInep? conflito = await leitor.ObterParaDecisaoAsync(command.ProcessoSeletivoId, command.EtapaProcessoId,
            command.Edicao, command.OcorrenciaId, cancellationToken).ConfigureAwait(false);
        LinhasQueConcorremNoCurso? apuracao = CriarApuracao(escopo);
        conflito = conflito is null ? null : apuracao?.Completar(conflito) ?? conflito;
        LinhaDoConflito? linha = conflito?.Linhas.FirstOrDefault(item => item.NumeroDaLinha == command.NumeroDaLinha && item.Avaliacoes.Any(avaliacao => avaliacao.OfertaCursoId == command.OfertaCursoId));
        DecisaoDoConflitoDoInep? vigente = await ObterVigenteAsync(command, conflito, linha, textoParaComparacao, cancellationToken).ConfigureAwait(false);
        bool repetida = await RepetidaAsync(vigente, linha, justificativa.IsSuccess ? justificativa.Value : textoParaComparacao, cancellationToken).ConfigureAwait(false);
        recusas.AddRange(ConferenciaDaDecisaoDoConflito.Conferir(conflito, command.OfertaCursoId, command.NumeroDaLinha, repetida, LinhasEliminadas(apuracao, conflito, command.OfertaCursoId), linha));
        if (recusas.Count > 0) return Result<DecisaoVigenteDoConflitoDto>.ValidationFailure(recusas);
        return await GravarESalvarAsync(command, conflito!, linha!, justificativa.Value!, instante, vigente?.Id, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> RepetidaAsync(DecisaoDoConflitoDoInep? vigente, LinhaDoConflito? linha,
        TextoSensivel? texto, CancellationToken cancellationToken) =>
        vigente is not null && linha is not null && texto is not null && vigente.LinhaDoConflitoId == linha.Id &&
        await gravacao.EhRepeticaoDaVigenteAsync(texto, vigente, cancellationToken).ConfigureAwait(false);

    private static LinhasQueConcorremNoCurso? CriarApuracao(Result<EscopoDeNotasDoEnem> escopo)
    {
        if (escopo.IsFailure) return null;
        EscopoDeNotasDoEnem valor = escopo.Value!;
        return LinhasQueConcorremNoCurso.De(valor.Configuracao, valor.EtapaProcessoId,
            EdicaoDoEnemDaNota.De(valor.EdicaoCodigo).Ano);
    }

    private async Task<DecisaoDoConflitoDoInep?> ObterVigenteAsync(
        DecidirConflitoDoRetornoDoInepCommand command, ConflitoDoRetornoDoInep? conflito, LinhaDoConflito? linha,
        TextoSensivel? textoParaComparacao, CancellationToken cancellationToken)
    {
        if (conflito?.CursosAtuais.Contains(command.OfertaCursoId) != true || linha is null || textoParaComparacao is null) return null;
        return await decisoes.ObterVigenteAsync(command.OcorrenciaId, command.OfertaCursoId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DecisaoVigenteDoConflitoDto>> GravarESalvarAsync(DecidirConflitoDoRetornoDoInepCommand command,
        ConflitoDoRetornoDoInep conflito, LinhaDoConflito linha, TextoSensivel justificativa, DateTimeOffset instante, Guid? vigenteId, CancellationToken cancellationToken)
    {
        (DecisaoDoConflitoDoInep decisao, int numeroDaLinha) = await GravarAsync(command, conflito, linha, justificativa, instante, vigenteId, cancellationToken).ConfigureAwait(false);
        try { await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false); }
        catch (Exception excecao) when (OptimisticConcurrencyViolation.Is(excecao) || DecisaoDoConflitoDoInepConstraintViolation.EhConflito(excecao))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result<DecisaoVigenteDoConflitoDto>.Failure(Conflito());
        }
        return Result<DecisaoVigenteDoConflitoDto>.Success(new(decisao.Id, numeroDaLinha, decisao.DecididoPorNome, decisao.DecididoEm));
    }

    private static HashSet<int> LinhasEliminadas(LinhasQueConcorremNoCurso? apuracao, ConflitoDoRetornoDoInep? conflito, Guid curso)
    {
        if (apuracao is null || conflito is null) return [];
        return apuracao.Apurar(conflito, curso).Where(static linha => linha.Eliminada)
            .Select(static linha => linha.Valor.NumeroDaLinha).ToHashSet();
    }

    private static DomainError Conflito() => new("uniplus.concorrencia.conflito",
        "Outra escolha de linha para este candidato e curso foi registrada ao mesmo tempo. Confira a escolha atual e repita a operação.");

    private static bool InterrompePorEscopo(DomainError erro) => erro.Code is not
        (NotasDoEnemErrorCodes.EdicaoNaoAdmitida or NotasDoEnemErrorCodes.EtapaNaoEncontrada or NotasDoEnemErrorCodes.EtapaSemNotaDoEnem);

    private static void AdicionarRecusaDoPeriodo(DecidirConflitoDoRetornoDoInepCommand command, EscopoDaEtapaDoEnem? etapa,
        DateTimeOffset instante, List<FieldError> recusas)
    {
        if (etapa is null) return;
        DomainError? periodo = ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(etapa.Configuracao, command.AtoAutorizado.Fase.FaseId, instante);
        if (periodo is not null) recusas.Add(new(Field: null, periodo));
    }

    private async Task<(DecisaoDoConflitoDoInep Decisao, int NumeroDaLinha)> GravarAsync(DecidirConflitoDoRetornoDoInepCommand command,
        ConflitoDoRetornoDoInep conflito, LinhaDoConflito linha, TextoSensivel justificativa,
        DateTimeOffset instante, Guid? vigenteId, CancellationToken cancellationToken)
    {
        AvaliacaoDaLinhaDoConflito dados = linha.Avaliacoes.Single(item => item.OfertaCursoId == command.OfertaCursoId);
        AvaliacaoDoConflito avaliacao = AvaliacaoDoConflito.Criar(linha.Id, conflito.OcorrenciaId,
            new AvaliacaoDaLinhaEmConflito(conflito.InscricaoId, linha.NumeroDaLinha, dados.OfertaCursoId,
                dados.GrupoAreaEnemCodigo, new MediaPonderada(dados.SomaPonderada, dados.SomaDosPesos)));
        DecisaoDoConflitoDoInep decisao = await gravacao.GravarAsync((avaliacao, dados.Completada), command.AtoAutorizado.VersaoConfiguracaoId,
            command.AtoAutorizado.Vinculos.BancaId, justificativa, instante, vigenteId, cancellationToken).ConfigureAwait(false);
        return (decisao, linha.NumeroDaLinha);
    }
}
