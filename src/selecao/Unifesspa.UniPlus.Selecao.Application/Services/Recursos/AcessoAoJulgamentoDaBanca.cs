namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>
/// O acesso das consultas de julgamento: decide se a pessoa pode ver, registra o que será exibido e diz se ela conduz o
/// julgamento consultado. Nada é decifrado nem se lê dado de quem recorreu (ADR-0153).
/// </summary>
public sealed class AcessoAoJulgamentoDaBanca(
    IVerificadorDeAcesso verificador, AcessoAsInscricoesExibidas exibidas, IJulgamentosDeRecurso julgamentos,
    MontagemDaAtuacaoNoJulgamento montagem)
{
    internal async Task<Result<DecisaoPermitida>> DecidirAsync(
        Guid processoSeletivoId, AtoAutorizadoDaBanca ato, CancellationToken cancellationToken)
    {
        PermissionRequirement permissao = PermissaoSelecao.RecursosJulgar.Requisito;
        Result<ResourceContext> banca = ato.Recurso(processoSeletivoId, permissao.Sensibilidade);
        return banca.IsFailure
            ? Result<DecisaoPermitida>.Failure(AcessoAoProcesso.NaoEncontrado())
            : await exibidas.DecidirAsync(daClasse: null, permissao, banca.Value!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Um registro por inscrição dos julgamentos; a falha na gravação interrompe a consulta.</summary>
    internal Task RegistrarAsync(
        DecisaoPermitida exercida, IEnumerable<JulgamentoDeRecurso> aExibir, CancellationToken cancellationToken) =>
        exibidas.RegistrarAsync(exercida, aExibir.Select(static julgamento => julgamento.InscricaoId), cancellationToken);

    /// <summary>
    /// Para um julgamento só, nesta ordem: decide o acesso, localiza o julgamento sem decifrar, confere o impedimento e registra
    /// a inscrição. Só depois do sucesso se lê o julgamento completo ou dado de quem recorreu.
    /// </summary>
    internal async Task<Result> RegistrarDeUmJulgamentoAsync(Guid processoSeletivoId, AtoAutorizadoDaBanca ato, Guid julgamentoId,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<DecisaoPermitida> decidido = await DecidirAsync(processoSeletivoId, ato, cancellationToken).ConfigureAwait(false);
        if (decidido.IsFailure) { return Result.Failure(decidido.Error!); }

        Result<JulgamentoDeRecurso> localizado = await LocalizarSemDecifrarAsync(
            processoSeletivoId, ato.Vinculos.BancaId, julgamentoId, instante, cancellationToken).ConfigureAwait(false);
        if (localizado.IsFailure) { return Result.Failure(localizado.Error!); }

        await RegistrarAsync(decidido.Value!, [localizado.Value!], cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    /// <summary>
    /// Para ler o que a pessoa escreveu e enviou no recurso, nesta ordem: decide o acesso; localiza o julgamento da banca sem
    /// decifrar; confere o impedimento e se a regra da banca pode ser aplicada; exige o fim do prazo de recurso; onde uma só pessoa
    /// decide, exige que o recurso esteja com quem lê ou que ela conduza a banca; e só então registra a inscrição. O julgamento já
    /// decidido segue o mesmo caminho.
    /// </summary>
    internal async Task<Result<RecursoAbertoPelaBanca>> AbrirRecursoAsync(Guid processoSeletivoId, AtoAutorizadoDaBanca ato,
        Guid julgamentoId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<DecisaoPermitida> decidido = await DecidirAsync(processoSeletivoId, ato, cancellationToken).ConfigureAwait(false);
        if (decidido.IsFailure) { return Result<RecursoAbertoPelaBanca>.Failure(decidido.Error!); }

        JulgamentoDeRecurso? julgamento = await julgamentos
            .ObterDaBancaSemResultadoAsync(processoSeletivoId, ato.Vinculos.BancaId, julgamentoId, cancellationToken).ConfigureAwait(false);
        if (julgamento is null) { return Result<RecursoAbertoPelaBanca>.Failure(JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado()); }

        DomainError? recusa = await RecusaDaLeituraAsync(processoSeletivoId, ato, julgamento, instante, cancellationToken)
            .ConfigureAwait(false);
        if (recusa is not null) { return Result<RecursoAbertoPelaBanca>.Failure(recusa); }

        await RegistrarAsync(decidido.Value!, [julgamento], cancellationToken).ConfigureAwait(false);
        return Result<RecursoAbertoPelaBanca>.Success(new(julgamento, decidido.Value!));
    }

    /// <summary>Registra o arquivo do recurso que a pessoa abre; a falha na gravação interrompe a abertura.</summary>
    internal Task RegistrarAberturaDoArquivoAsync(RecursoAbertoPelaBanca aberto, Guid arquivoId, CancellationToken cancellationToken) =>
        verificador.RegistrarParaCadaAsync(aberto.Decisao, ResourceTiposSelecao.DocumentoDaInscricao, [arquivoId],
            resourceEhInscricao: false, cancellationToken);

    private async Task<DomainError?> RecusaDaLeituraAsync(Guid processoSeletivoId, AtoAutorizadoDaBanca ato,
        JulgamentoDeRecurso julgamento, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        CondicoesDoJulgamento condicoes = await montagem
            .MontarAsync(julgamento, ato.Vinculos.BancaId, instante, cancellationToken).ConfigureAwait(false);
        if (condicoes.BancaImpedida) { return AcessoAoProcesso.NaoEncontrado(); }
        if (condicoes.Atuacao is not { } atuacao) { return JulgamentoDeRecursoErrors.DeliberacaoNaoSuportada(); }
        if (julgamento.SituacaoEm(condicoes.FimDoPrazo, instante) == SituacaoDoJulgamento.AguardandoFimDoPrazo)
        {
            return JulgamentoDeRecursoErrors.PrazoEmCurso();
        }

        if (!atuacao.UmaSoPessoaDecide || julgamento.EstaCom(atuacao)) { return null; }
        return await PodeAsync(processoSeletivoId, ato, PermissaoSelecao.RecursosPresidirJulgamento, cancellationToken).ConfigureAwait(false)
            ? null
            : JulgamentoDeRecursoErrors.NaoEstaComVoce();
    }

    // A mesma conferência de quem propõe e decide: a forma da versão vigente e, quando a que rege decide de outra, também a dela.
    internal async Task<bool> ConduzAsync(Guid processoSeletivoId, AtoAutorizadoDaBanca ato, CondicoesDoJulgamento condicoes,
        CancellationToken cancellationToken)
    {
        PermissaoSelecao doAto = PermissaoDeConduzirOJulgamento.DoAto(ato);
        PermissaoSelecao daRegente = condicoes.Atuacao is { } atuacao ? PermissaoDeConduzirOJulgamento.DaAtuacao(atuacao) : doAto;
        return await PodeAsync(processoSeletivoId, ato, doAto, cancellationToken).ConfigureAwait(false)
            && (daRegente == doAto
                || await PodeAsync(processoSeletivoId, ato, daRegente, cancellationToken).ConfigureAwait(false));
    }

    private async Task<bool> PodeAsync(Guid processoSeletivoId, AtoAutorizadoDaBanca ato, PermissaoSelecao permissao,
        CancellationToken cancellationToken) =>
        await CapacidadesNosAtosDoInep.PodeNoContextoAsync(verificador, processoSeletivoId, ato, permissao, cancellationToken)
            .ConfigureAwait(false) is ResultadoDoAcesso.Permitido;

    // A banca que não pode julgar o recurso recebe a resposta de quem não tem permissão.
    private async Task<Result<JulgamentoDeRecurso>> LocalizarSemDecifrarAsync(Guid processoSeletivoId, Guid bancaId,
        Guid julgamentoId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        JulgamentoDeRecurso? julgamento = (await julgamentos
                .ListarEncaminhadosABancaAsync(processoSeletivoId, bancaId, cancellationToken).ConfigureAwait(false))
            .SingleOrDefault(candidato => candidato.Id == julgamentoId);
        if (julgamento is null) { return Result<JulgamentoDeRecurso>.Failure(JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado()); }

        IReadOnlyDictionary<Guid, ImpedimentoDaBanca> impedimentos = await montagem
            .ConferirImpedimentoAsync(bancaId, [julgamento], instante, cancellationToken).ConfigureAwait(false);
        return impedimentos.GetValueOrDefault(julgamento.Id) == ImpedimentoDaBanca.Impedida
            ? Result<JulgamentoDeRecurso>.Failure(AcessoAoProcesso.NaoEncontrado())
            : Result<JulgamentoDeRecurso>.Success(julgamento);
    }
}
