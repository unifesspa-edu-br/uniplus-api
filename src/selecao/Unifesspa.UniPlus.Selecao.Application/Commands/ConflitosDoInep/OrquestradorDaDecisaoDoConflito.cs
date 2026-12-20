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
        Result<TextoSensivel> justificativa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(justificativa);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(command.ProcessoSeletivoId, command.EtapaProcessoId,
            command.Edicao, command.AtoAutorizado.VersaoConfiguracaoId, exigeNotaDoEnem: true, cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure && InterrompePorEscopo(escopo.Error!))
            return Result<DecisaoVigenteDoConflitoDto>.ValidationFailure(escopo.Errors);
        List<FieldError> recusas = [.. justificativa.Errors, .. escopo.Errors];
        DateTimeOffset instante = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        AdicionarRecusaDoPeriodo(command, escopo, instante, recusas);
        return await ConferirEGravarAsync(command, justificativa, escopo, recusas, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DecisaoVigenteDoConflitoDto>> ConferirEGravarAsync(DecidirConflitoDoRetornoDoInepCommand command,
        Result<TextoSensivel> justificativa, Result<EscopoDeNotasDoEnem> escopo, List<FieldError> recusas, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (!await DesignacaoSobTrava.ConferirAsync(verificador, command.AtoAutorizado, command.ProcessoSeletivoId,
            PermissaoSelecao.NotasEnemResolverConflito.Requisito, cancellationToken).ConfigureAwait(false))
            return Result<DecisaoVigenteDoConflitoDto>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
        ConflitoDoRetornoDoInep? conflito = await leitor.ObterAsync(command.ProcessoSeletivoId, command.EtapaProcessoId,
            command.Edicao, command.OcorrenciaId, cancellationToken).ConfigureAwait(false);
        bool repetida = await EhRepetidaAsync(command, conflito, cancellationToken).ConfigureAwait(false);
        recusas.AddRange(ConferenciaDaDecisaoDoConflito.Conferir(conflito, command.OfertaCursoId, command.NumeroDaLinha, repetida, LinhasEliminadas(escopo, conflito, command.OfertaCursoId)));
        if (recusas.Count > 0) return Result<DecisaoVigenteDoConflitoDto>.ValidationFailure(recusas);
        return await GravarESalvarAsync(command, conflito!, justificativa.Value!, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DecisaoVigenteDoConflitoDto>> GravarESalvarAsync(DecidirConflitoDoRetornoDoInepCommand command,
        ConflitoDoRetornoDoInep conflito, TextoSensivel justificativa, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        (DecisaoDoConflitoDoInep decisao, int numeroDaLinha) = await GravarAsync(command, conflito, justificativa, instante, cancellationToken).ConfigureAwait(false);
        try { await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false); }
        catch (Exception excecao) when (OptimisticConcurrencyViolation.Is(excecao) || DecisaoDoConflitoDoInepConstraintViolation.EhConflito(excecao))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result<DecisaoVigenteDoConflitoDto>.Failure(Conflito());
        }
        return Result<DecisaoVigenteDoConflitoDto>.Success(new(decisao.Id, numeroDaLinha, decisao.DecididoPorNome, decisao.DecididoEm));
    }

    private static HashSet<int> LinhasEliminadas(Result<EscopoDeNotasDoEnem> escopo, ConflitoDoRetornoDoInep? conflito, Guid curso)
    {
        if (escopo.IsFailure || conflito is null) return new HashSet<int>();
        EscopoDeNotasDoEnem valor = escopo.Value!;
        return LinhasQueConcorremNoCurso.De(valor.Configuracao, valor.EtapaProcessoId, EdicaoDoEnemDaNota.De(valor.EdicaoCodigo).Ano)
            .Apurar(conflito, curso).Where(static linha => linha.Eliminada).Select(static linha => linha.Valor.NumeroDaLinha).ToHashSet();
    }

    private static DomainError Conflito() => new("uniplus.concorrencia.conflito",
        "Outra escolha de linha para este candidato e curso foi registrada ao mesmo tempo. Confira a escolha atual e repita a operação.");

    private static bool InterrompePorEscopo(DomainError erro) => erro.Code is not
        (NotasDoEnemErrorCodes.EdicaoNaoAdmitida or NotasDoEnemErrorCodes.EtapaNaoEncontrada or NotasDoEnemErrorCodes.EtapaSemNotaDoEnem);

    private static void AdicionarRecusaDoPeriodo(DecidirConflitoDoRetornoDoInepCommand command, Result<EscopoDeNotasDoEnem> escopo,
        DateTimeOffset instante, List<FieldError> recusas)
    {
        if (escopo.IsFailure) return;
        DomainError? periodo = ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(escopo.Value!, command.AtoAutorizado.Fase.FaseId, instante);
        if (periodo is not null) recusas.Add(new(Field: null, periodo));
    }

    private async Task<bool> EhRepetidaAsync(DecidirConflitoDoRetornoDoInepCommand command,
        ConflitoDoRetornoDoInep? conflito, CancellationToken cancellationToken)
    {
        if (conflito?.CursosAtuais.Contains(command.OfertaCursoId) != true || !TextoSensivel.EhValido(command.Justificativa)) return false;
        LinhaDoConflito? linha = conflito.Linhas.FirstOrDefault(item => item.NumeroDaLinha == command.NumeroDaLinha && item.Avaliacoes.Any(avaliacao => avaliacao.OfertaCursoId == command.OfertaCursoId));
        if (linha is null) return false;
        (DecisaoDoConflitoDoInep Decisao, AvaliacaoDoConflito Avaliacao)? vigente = await decisoes.ObterVigenteAsync(command.OcorrenciaId, command.OfertaCursoId, cancellationToken).ConfigureAwait(false);
        if (vigente is null || vigente.Value.Avaliacao.LinhaDoConflitoId != linha.Id) return false;
        return await gravacao.EhRepeticaoDaVigenteAsync(TextoSensivel.Criar(command.Justificativa), command.NumeroDaLinha,
            (vigente.Value.Decisao, linha.NumeroDaLinha), cancellationToken).ConfigureAwait(false);
    }

    private async Task<(DecisaoDoConflitoDoInep Decisao, int NumeroDaLinha)> GravarAsync(DecidirConflitoDoRetornoDoInepCommand command,
        ConflitoDoRetornoDoInep conflito, TextoSensivel justificativa,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        LinhaDoConflito linha = conflito.Linhas.Single(item => item.NumeroDaLinha == command.NumeroDaLinha);
        AvaliacaoDaLinhaDoConflito dados = linha.Avaliacoes.Single(item => item.OfertaCursoId == command.OfertaCursoId);
        AvaliacaoDoConflito avaliacao = AvaliacaoDoConflito.Criar(linha.Id, conflito.OcorrenciaId,
            new AvaliacaoDaLinhaEmConflito(conflito.InscricaoId, linha.NumeroDaLinha, dados.OfertaCursoId,
                dados.GrupoAreaEnemCodigo, new MediaPonderada(dados.SomaPonderada, dados.SomaDosPesos)));
        DecisaoDoConflitoDoInep decisao = await gravacao.GravarAsync(avaliacao, command.AtoAutorizado.VersaoConfiguracaoId,
            command.AtoAutorizado.Vinculos.BancaId, justificativa, instante, cancellationToken).ConfigureAwait(false);
        return (decisao, linha.NumeroDaLinha);
    }
}
