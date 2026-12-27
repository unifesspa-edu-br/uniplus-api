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

/// <summary>Os julgamentos encaminhados à banca, com o que dela se vê e o que a deixa começar cada um.</summary>
/// <param name="Visiveis">
/// Os que a banca vê: ficam de fora os que ela está impedida de julgar e os que aguardam o reexame de documento reenviado.
/// </param>
/// <param name="Impedimentos">Os dos julgamentos em que a banca declara o impedimento de quem avaliou.</param>
/// <param name="Inicios">De que depende começar cada um, pelo identificador do julgamento.</param>
internal sealed record JulgamentosEncaminhadosABanca(
    IReadOnlyList<Guid> Visiveis,
    IReadOnlyDictionary<Guid, ImpedimentoDaBanca> Impedimentos,
    IReadOnlyDictionary<Guid, InicioDoJulgamento> Inicios);

/// <summary>
/// O acesso das consultas de julgamento: decide se a pessoa pode ver, diz o que a banca vê, registra o que será exibido e diz se
/// ela conduz o julgamento consultado. Nada é decifrado nem se lê dado de quem recorreu (ADR-0153). O recurso com documento
/// reenviado por reexaminar ainda não é da banca que julga, e para ela não existe.
/// </summary>
public sealed class AcessoAoJulgamentoDaBanca(
    IVerificadorDeAcesso verificador, AcessoAsInscricoesExibidas exibidas, IJulgamentosDeRecurso julgamentos,
    MontagemDaAtuacaoNoJulgamento montagem, InicioDosJulgamentos inicios)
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

    /// <summary>Entre os julgamentos encaminhados à banca, o que ela vê. Os julgamentos precisam vir com os recursos.</summary>
    internal async Task<JulgamentosEncaminhadosABanca> ConferirEncaminhadosAsync(
        Guid bancaId, IReadOnlyList<JulgamentoDeRecurso> daBanca, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, ImpedimentoDaBanca> impedimentos = await montagem
            .ConferirImpedimentoAsync(bancaId, daBanca, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, InicioDoJulgamento> dosJulgamentos = await inicios
            .ListarAsync(daBanca, instante, cancellationToken).ConfigureAwait(false);
        IEnumerable<JulgamentoDeRecurso> visiveis = daBanca.Where(julgamento =>
            impedimentos.GetValueOrDefault(julgamento.Id) != ImpedimentoDaBanca.Impedida
            && !AguardaReexame(julgamento, dosJulgamentos[julgamento.Id], instante));

        return new([.. visiveis.Select(static julgamento => julgamento.Id)], impedimentos, dosJulgamentos);
    }

    /// <summary>Um registro por inscrição dos julgamentos; a falha na gravação interrompe a consulta.</summary>
    internal Task RegistrarAsync(
        DecisaoPermitida exercida, IEnumerable<JulgamentoDeRecurso> aExibir, CancellationToken cancellationToken) =>
        exibidas.RegistrarAsync(exercida, aExibir.Select(static julgamento => julgamento.InscricaoId), cancellationToken);

    /// <summary>
    /// Para um julgamento só, nesta ordem: decide o acesso, localiza o julgamento sem decifrar, confere o impedimento e o reexame
    /// pendente e registra a inscrição. Só depois do sucesso se lê o julgamento completo ou dado de quem recorreu.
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
    /// decifrar; confere o impedimento e se a regra da banca pode ser aplicada; exige o fim do prazo de recurso e o reexame
    /// concluído; onde uma só pessoa decide, exige que o recurso esteja com quem lê ou que ela conduza a banca; e só então
    /// registra a inscrição. O julgamento já decidido segue o mesmo caminho.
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
        if (RecusaDoInicio(julgamento, condicoes.Inicio, instante) is { } aindaNaoComecou) { return aindaNaoComecou; }

        if (!atuacao.UmaSoPessoaDecide || julgamento.EstaCom(atuacao)) { return null; }
        return await PodeAsync(processoSeletivoId, ato, PermissaoSelecao.RecursosPresidirJulgamento, cancellationToken).ConfigureAwait(false)
            ? null
            : JulgamentoDeRecursoErrors.NaoEstaComVoce();
    }

    private static DomainError? RecusaDoInicio(JulgamentoDeRecurso julgamento, InicioDoJulgamento inicio, DateTimeOffset instante)
    {
        if (AguardaReexame(julgamento, inicio, instante)) { return JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado(); }

        return julgamento.SituacaoEm(inicio, instante) == SituacaoDoJulgamento.AguardandoFimDoPrazo
            ? JulgamentoDeRecursoErrors.PrazoEmCurso()
            : null;
    }

    private static bool AguardaReexame(JulgamentoDeRecurso julgamento, InicioDoJulgamento inicio, DateTimeOffset instante) =>
        julgamento.SituacaoEm(inicio, instante) == SituacaoDoJulgamento.AguardandoReexame;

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

        DomainError? recusa = await RecusaDaVisaoAsync(bancaId, julgamento, instante, cancellationToken).ConfigureAwait(false);
        return recusa is null
            ? Result<JulgamentoDeRecurso>.Success(julgamento)
            : Result<JulgamentoDeRecurso>.Failure(recusa);
    }

    private async Task<DomainError?> RecusaDaVisaoAsync(
        Guid bancaId, JulgamentoDeRecurso julgamento, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, ImpedimentoDaBanca> impedimentos = await montagem
            .ConferirImpedimentoAsync(bancaId, [julgamento], instante, cancellationToken).ConfigureAwait(false);
        if (impedimentos.GetValueOrDefault(julgamento.Id) == ImpedimentoDaBanca.Impedida) { return AcessoAoProcesso.NaoEncontrado(); }

        IReadOnlyDictionary<Guid, InicioDoJulgamento> dele = await inicios
            .ListarAsync([julgamento], instante, cancellationToken).ConfigureAwait(false);
        return AguardaReexame(julgamento, dele[julgamento.Id], instante) ? JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado() : null;
    }
}
