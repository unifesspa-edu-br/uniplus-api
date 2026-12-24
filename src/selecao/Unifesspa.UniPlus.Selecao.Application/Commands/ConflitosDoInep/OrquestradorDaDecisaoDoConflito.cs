namespace Unifesspa.UniPlus.Selecao.Application.Commands.ConflitosDoInep;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConflitosDoInep;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class OrquestradorDaDecisaoDoConflito(ResolvedorDoEscopoDeNotasDoEnem escopos,
    ILeitorDosConflitosDoRetornoDoInep leitor,
    GravacaoDaDecisaoDoConflito gravacao, IUnitOfWork unitOfWork, TimeProvider relogio, IVerificadorDeAcesso verificador,
    ConferenciaDoPreliminarDaClassificacao preliminar)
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
        LinhasQueConcorremNoCurso? apuracao = CriarApuracao(escopo);
        ConflitoDoRetornoDoInep? conflito = await LerComAsAvaliacoesAsync(command, apuracao, cancellationToken).ConfigureAwait(false);
        LinhaDoConflito? linha = conflito?.Linhas.FirstOrDefault(item => item.NumeroDaLinha == command.NumeroDaLinha && item.Avaliacoes.Any(avaliacao => avaliacao.OfertaCursoId == command.OfertaCursoId));
        (DecisaoDoConflitoDoInep? vigente, bool repetida) = await gravacao.ConferirVigenteAsync(command.OcorrenciaId, command.OfertaCursoId,
            conflito?.CursosAtuais.Contains(command.OfertaCursoId) == true, linha,
            TextoParaComparacao(justificativa, textoParaComparacao), cancellationToken).ConfigureAwait(false);
        recusas.AddRange(ConferenciaDaDecisaoDoConflito.Conferir(conflito, command.OfertaCursoId, command.NumeroDaLinha, repetida, LinhasEliminadas(apuracao, conflito, command.OfertaCursoId), linha));
        recusas.AddRange(await RecusasDaTrocaDeLinhaAsync(escopo, vigente, linha, cancellationToken).ConfigureAwait(false));
        if (recusas.Count > 0) return Result<DecisaoVigenteDoConflitoDto>.ValidationFailure(recusas);
        return await GravarESalvarAsync(command, conflito!, linha!, justificativa.Value!, instante, vigente?.Id, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ConflitoDoRetornoDoInep?> LerComAsAvaliacoesAsync(DecidirConflitoDoRetornoDoInepCommand command,
        LinhasQueConcorremNoCurso? apuracao, CancellationToken cancellationToken)
    {
        ConflitoDoRetornoDoInep? conflito = await leitor.ObterParaDecisaoAsync(command.ProcessoSeletivoId, command.EtapaProcessoId,
            command.Edicao, command.OcorrenciaId, cancellationToken).ConfigureAwait(false);
        return conflito is null ? null : apuracao?.Completar(conflito) ?? conflito;
    }

    private static bool TrocaALinha(DecisaoDoConflitoDoInep? vigente, LinhaDoConflito linha) =>
        vigente is not null && vigente.LinhaDoConflitoId != linha.Id;

    private async Task<IEnumerable<FieldError>> RecusasDaTrocaDeLinhaAsync(Result<EscopoDeNotasDoEnem> escopo,
        DecisaoDoConflitoDoInep? vigente, LinhaDoConflito? linha, CancellationToken cancellationToken)
    {
        if (escopo.IsFailure || linha is null || !TrocaALinha(vigente, linha)) return [];
        EscopoDeNotasDoEnem valor = escopo.Value!;
        Result<bool> publicado = await preliminar.JaPublicadoAsync(
            valor.ProcessoSeletivoId, valor.NumeroDaVersao, valor.Configuracao, cancellationToken).ConfigureAwait(false);
        if (publicado.IsFailure) return [new(Field: null, publicado.Error!)];
        return publicado.Value ? [new(Field: null, TrocaDepoisDaPublicacao())] : [];
    }

    private static DomainError TrocaDepoisDaPublicacao() => new(NotasDoEnemErrorCodes.EscolhaDaLinhaDepoisDaPublicacao,
        "A escolha da linha não pode mudar depois de publicado o resultado preliminar da classificação. A correção de um caso individual é feita por recurso, quando o edital o prevê contra o resultado preliminar.");

    private static TextoSensivel? TextoParaComparacao(Result<TextoSensivel> justificativa, TextoSensivel? texto) =>
        justificativa.IsSuccess ? justificativa.Value : texto;

    private static LinhasQueConcorremNoCurso? CriarApuracao(Result<EscopoDeNotasDoEnem> escopo)
    {
        if (escopo.IsFailure) return null;
        EscopoDeNotasDoEnem valor = escopo.Value!;
        return LinhasQueConcorremNoCurso.De(valor.Configuracao, valor.EtapaProcessoId,
            EdicaoDoEnemDaNota.De(valor.EdicaoCodigo).Ano);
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
        return Result<DecisaoVigenteDoConflitoDto>.Success(new(decisao.Id, numeroDaLinha, decisao.DecididoPorNome, decisao.DecididoEm, null));
    }

    private static HashSet<int> LinhasEliminadas(LinhasQueConcorremNoCurso? apuracao, ConflitoDoRetornoDoInep? conflito, Guid curso)
    {
        if (apuracao is null || conflito is null) return [];
        return apuracao.Apurar(conflito, curso).Where(static linha => linha.Eliminada)
            .Select(static linha => linha.Valor.NumeroDaLinha).ToHashSet();
    }

    private static DomainError Conflito() => new(ConcorrenciaErrorCodes.Conflito,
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
            new AvaliacaoDaLinhaEmConflito(conflito.Inscricao.Id, linha.NumeroDaLinha, dados.OfertaCursoId,
                dados.GrupoAreaEnemCodigo, new MediaPonderada(dados.SomaPonderada, dados.SomaDosPesos)));
        DecisaoDoConflitoDoInep decisao = await gravacao.GravarAsync((avaliacao, dados.Completada), command.AtoAutorizado.VersaoConfiguracaoId,
            command.AtoAutorizado.Vinculos.BancaId, justificativa, instante, vigenteId, cancellationToken).ConfigureAwait(false);
        return (decisao, linha.NumeroDaLinha);
    }
}
