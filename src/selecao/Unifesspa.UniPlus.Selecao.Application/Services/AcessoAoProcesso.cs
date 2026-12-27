namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// O ponto único em que a Seleção decide uma permissão que vale na unidade dona do processo (ADR-0078,
/// ADR-0151): as fábricas montam o resource com a unidade, o processo e o alvo, e a decisão é entregue ao ponto de
/// decisão. A permissão só vale na unidade em que foi concedida, então a decisão precisa do processo carregado — por
/// isso não cabe ao filtro de permissão do catálogo, que roda antes de saber qual processo é.
/// </summary>
public static class AcessoAoProcesso
{
    internal static DomainError VersaoNaoEncontrada(int numero) => new("ProcessoSeletivo.VersaoNaoEncontrada", $"A versão {numero} não foi encontrada para o processo seletivo.");

    // A sensibilidade do resource é a base da decisão: vale a maior entre ela e a da permissão. O processo parte da
    // menor, de modo que vale a da permissão; a inscrição guarda dado pessoal, então parte de pessoal.

    /// <summary>O resource do processo na unidade dona; sem <paramref name="processoId"/>, o alvo é a unidade (a criação de processo).</summary>
    public static ResourceContext ResourceDoProcesso(Guid unidadeId, Guid? processoId) =>
        ResourceContext.From(ResourceTiposSelecao.ProcessoSeletivo, ClassificacaoDeProtecao.Publico, unidadeId, processoId).Value!;

    /// <summary>
    /// O resource de uma inscrição, ou de todas as do processo quando <paramref name="inscricaoId"/> é nulo. É dado
    /// pessoal por natureza, então a sensibilidade é pessoal qualquer que seja a classe do item pedido: toda decisão
    /// sobre ele entra no registro de acessos. É a única definição de que a inscrição é pessoal.
    /// </summary>
    public static ResourceContext ResourceDaInscricao(Guid unidadeId, Guid processoId, Guid? inscricaoId) =>
        ResourceContext.From(
            ResourceTiposSelecao.Inscricao, ClassificacaoDeProtecao.Pessoal, unidadeId, processoId, resourceId: inscricaoId,
            inscricaoId: inscricaoId).Value!;

    /// <summary>
    /// O resource de um campo da inscrição: o registro do acesso nomeia o dado e, no grupo que se repete, a ocorrência.
    /// </summary>
    public static ResourceContext ResourceDoCampo(
        Guid unidadeId, Guid processoId, Guid inscricaoId, string dadoCodigo, string? ocorrencia) =>
        ResourceDaInscricao(unidadeId, processoId, inscricaoId).ComCampo(dadoCodigo, ocorrencia).Value!;

    /// <summary>
    /// O resource de um documento da inscrição, com a sensibilidade da classificação congelada da exigência a que o
    /// arquivo responde.
    /// </summary>
    public static ResourceContext ResourceDoDocumento(
        Guid unidadeId, Guid processoId, Guid inscricaoId, Guid arquivoId, ClassificacaoDeProtecao classificacao) =>
        ResourceContext.From(
            ResourceTiposSelecao.DocumentoDaInscricao, classificacao, unidadeId, processoId, resourceId: arquivoId,
            inscricaoId: inscricaoId).Value!;

    // Resources dos atos de quem atua por uma banca. A unidade é a que conduz a fase na versão vigente, e nunca a dona
    // do processo: quem recebe a banca numa fase conduzida por outra unidade atua nessa unidade. Cada tipo exige os
    // campos dele e rejeita identificador vazio; o resource leva sempre o processo, para que o impedimento por inscrição
    // valha, e os vínculos da banca, que a verificação de designação confere.

    /// <summary>
    /// A avaliação de uma inscrição numa etapa. É dado pessoal por natureza, como a inscrição, então a sensibilidade é
    /// pessoal e toda decisão sobre ela entra no registro de acessos.
    /// </summary>
    public static Result<ResourceContext> AvaliacaoDaInscricao(
        UnidadeDaFase fase, Guid processoId, Guid etapaId, Guid bancaId, Guid inscricaoId)
    {
        ArgumentNullException.ThrowIfNull(fase);

        return Montar(
            ResourceTiposSelecao.AvaliacaoDaInscricao, ClassificacaoDeProtecao.Pessoal, fase, processoId, (inscricaoId, inscricaoId),
            VinculosDaBanca.From(fase.FaseId, bancaId, etapaId));
    }

    /// <summary>
    /// Os atos da banca sobre a fase do processo, sem inscrição alvo: o recurso registrado é a própria banca. A classe de
    /// proteção é a que a permissão do ato declara, e a etapa vai quando a banca é de uma etapa da fase. A versão da
    /// configuração vai quando o lugar da banca vale numa versão publicada, e não na configuração em edição.
    /// </summary>
    public static Result<ResourceContext> BancaDaFase(
        UnidadeDaFase fase, Guid processoId, Guid bancaId, ClassificacaoDeProtecao classe, Guid? etapaId = null,
        Guid? versaoConfiguracaoId = null)
    {
        ArgumentNullException.ThrowIfNull(fase);

        return Montar(
            ResourceTiposSelecao.BancaDaFase, classe, fase, processoId, (bancaId, null),
            VinculosDaBanca.From(fase.FaseId, bancaId, etapaId, versaoConfiguracaoId));
    }

    /// <summary>
    /// O recurso da banca cujo lugar a versão publicada não resolve: leva só o processo, sem unidade nem banca, e o ponto de
    /// decisão o nega por falta do escopo, o que deixa a recusa registrada com quem a pediu. Com o processo vazio, que o recurso
    /// não aceita, devolve nulo, e o ponto de decisão avalia sem recurso e nega do mesmo modo.
    /// </summary>
    public static ResourceContext? BancaDaFaseSemLugar(Guid processoId)
    {
        Result<ResourceContext> semLugar = ResourceContext.From(
            ResourceTiposSelecao.BancaDaFase, ClassificacaoDeProtecao.Interno, processoId: processoId);

        return semLugar.IsSuccess ? semLugar.Value : null;
    }

    /// <summary>Os atos da banca sobre a fase quando o alvo é uma inscrição: o mesmo tipo, com a inscrição e sensibilidade pessoal.</summary>
    public static Result<ResourceContext> BancaDaFaseNaInscricao(UnidadeDaFase fase, Guid processoId, Guid bancaId, Guid inscricaoId)
    {
        ArgumentNullException.ThrowIfNull(fase);

        return Montar(
            ResourceTiposSelecao.BancaDaFase, ClassificacaoDeProtecao.Pessoal, fase, processoId, (inscricaoId, inscricaoId),
            VinculosDaBanca.From(fase.FaseId, bancaId));
    }

    private static Result<ResourceContext> Montar(
        string tipo, ClassificacaoDeProtecao sensibilidade, UnidadeDaFase fase, Guid processoId,
        (Guid? ResourceId, Guid? InscricaoId) alvo, Result<VinculosDaBanca> vinculos)
    {
        if (vinculos.IsFailure)
        {
            return Result<ResourceContext>.Failure(vinculos.Error!);
        }

        Result<ResourceContext> resource = ResourceContext.From(
            tipo, sensibilidade, fase.UnidadeId, processoId, resourceId: alvo.ResourceId, inscricaoId: alvo.InscricaoId);

        return resource.IsFailure
            ? resource
            : Result<ResourceContext>.Success(resource.Value!.ComVinculosDaBanca(vinculos.Value!));
    }

    /// <summary>
    /// Decide o pedido da permissão sobre o resource que a unidade dona monta. Sem unidade (processo inexistente) não
    /// há decisão a tomar sobre o resource: o acesso é negado sem consultar o ponto de decisão, que registraria como
    /// permitida uma operação sobre um resource que não existe.
    /// </summary>
    public static async Task<ResultadoDoAcesso> ExigirNaUnidadeAsync(
        IVerificadorDeAcesso verificador,
        Guid? unidadeId,
        PermissaoSelecao permissao,
        Func<Guid, ResourceContext> resource,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(resource);

        return unidadeId is { } unidade
            ? await verificador.ExigirAsync(permissao.Requisito, resource(unidade), cancellationToken).ConfigureAwait(false)
            : ResultadoDoAcesso.Negado;
    }

    /// <summary>
    /// Pergunta se a pessoa poderia exercer a permissão sobre o resource da unidade, sem registrar nada. Serve a mostrar
    /// ou filtrar o que ela pode fazer; quem entrega dado decide por <see cref="ExigirNaUnidadeAsync"/>.
    /// </summary>
    public static async Task<ResultadoDoAcesso> PodeNaUnidadeAsync(
        IVerificadorDeAcesso verificador,
        Guid? unidadeId,
        PermissaoSelecao permissao,
        Func<Guid, ResourceContext> resource,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(resource);

        return unidadeId is { } unidade
            ? await verificador.PodeAsync(permissao.Requisito, resource(unidade), cancellationToken).ConfigureAwait(false)
            : ResultadoDoAcesso.Negado;
    }

    /// <summary>
    /// Decide a permissão sobre o processo, ou sobre o rascunho que ainda não virou processo: a unidade dona é a da linha
    /// de um ou do outro. O que não existe nunca é permitido: não há unidade dona, e a resposta é a mesma de quem não tem
    /// a permissão, para não revelar que o processo existe.
    /// </summary>
    public static async Task<ResultadoDoAcesso> VerificarAsync(
        IVerificadorDeAcesso verificador,
        IUnidadeDonaDoProcesso unidades,
        Guid processoId,
        PermissaoSelecao permissao,
        Func<Guid, ResourceContext> resource,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(unidades);

        Guid? unidade = await unidades.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);
        return await ExigirNaUnidadeAsync(verificador, unidade, permissao, resource, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// O resource da ação interna de uma fase, na unidade que conduz a fase. Leva sempre o processo: sem ele o
    /// impedimento por inscrição aprovaria quem está inscrito.
    /// </summary>
    public static ResourceContext ResourceDaFase(UnidadeDaFase fase, Guid processoId)
    {
        ArgumentNullException.ThrowIfNull(fase);

        return ResourceContext.From(
            ResourceTiposSelecao.FaseDoProcesso, ClassificacaoDeProtecao.Publico, fase.UnidadeId, processoId,
            resourceId: fase.FaseId).Value!;
    }

    /// <summary>
    /// O resource da classificação do processo, na unidade que conduz a fase do item do edital. As consultas dela listam
    /// inscrições: a sensibilidade é pessoal, e toda decisão entra no registro de acessos.
    /// </summary>
    public static ResourceContext ResourceDaClassificacao(UnidadeDaFase fase, Guid processoId)
    {
        ArgumentNullException.ThrowIfNull(fase);

        return ResourceContext.From(
            ResourceTiposSelecao.FaseDoProcesso, ClassificacaoDeProtecao.Pessoal, fase.UnidadeId, processoId,
            resourceId: fase.FaseId).Value!;
    }

    /// <summary>
    /// O resource da indicação da banca, na unidade que cuida das bancas. Leva o processo, para que o impedimento por inscrição valha, e
    /// é sensível: quem espera a indicação pode ter sido convocado pela condição que a banca analisa.
    /// </summary>
    public static ResourceContext ResourceDaIndicacaoDeBanca(UnidadeDaFase fase, Guid processoId)
    {
        ArgumentNullException.ThrowIfNull(fase);

        return ResourceContext.From(
            ResourceTiposSelecao.FaseDoProcesso, ClassificacaoDeProtecao.Sensivel, fase.UnidadeId, processoId,
            resourceId: fase.FaseId).Value!;
    }

    /// <summary>
    /// Decide a ação interna de uma fase na unidade que a conduz na versão publicada vigente (ADR-0079), e não na dona
    /// do processo. A fase que não se resolve não tem unidade sobre a qual decidir: o acesso é negado sem recorrer à
    /// dona e sem consultar o ponto de decisão, como no processo inexistente. A ação que por natureza não tem fase
    /// decide na dona, por <see cref="VerificarAsync"/>.
    /// </summary>
    /// <remarks>Recebe o requisito porque a permissão pode ser do catálogo de outro módulo, que a pede por <c>Selecao.Contracts</c>.</remarks>
    public static async Task<ResultadoDoAcesso> ExigirNaFaseAsync(
        IVerificadorDeAcesso verificador,
        IUnidadeDaFaseNaVersaoVigente fases,
        Guid processoId,
        Guid faseId,
        PermissionRequirement permissao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fases);

        UnidadeDaFase? fase = await fases.DaFaseAsync(processoId, faseId, cancellationToken).ConfigureAwait(false);
        return await ExigirNaUnidadeDaFaseAsync(verificador, fase, processoId, permissao, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Decide a ação interna de uma fase por qualquer uma das permissões, na unidade que conduz a fase na versão publicada
    /// vigente. A fase que não se resolve é negada sem consultar o ponto de decisão.
    /// </summary>
    public static async Task<ResultadoDoAcesso> ExigirAlgumaNaFaseAsync(
        IVerificadorDeAcesso verificador,
        IUnidadeDaFaseNaVersaoVigente fases,
        Guid processoId,
        Guid faseId,
        IReadOnlyList<PermissaoSelecao> permissoes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fases);

        UnidadeDaFase? fase = await fases.DaFaseAsync(processoId, faseId, cancellationToken).ConfigureAwait(false);
        return fase is null
            ? ResultadoDoAcesso.Negado
            : await ExigirAlgumaAsync(verificador, permissoes, ResourceDaFase(fase, processoId), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Decide a ação sobre o resource por qualquer uma das permissões, avaliadas na ordem dada, e registra um só desfecho:
    /// a negativa de uma não fica como recusa quando outra permite. O impedimento e a identidade incompleta não passam à
    /// permissão seguinte.
    /// </summary>
    public static async Task<ResultadoDoAcesso> ExigirAlgumaAsync(
        IVerificadorDeAcesso verificador,
        IReadOnlyList<PermissaoSelecao> permissoes,
        ResourceContext resource,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(permissoes);

        List<DecisaoDeAcesso> decisoes = await AvaliarAteDecidirAsync(verificador, permissoes, resource, cancellationToken).ConfigureAwait(false);
        await verificador.RegistrarDesfechoAsync(decisoes, IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        return DesfechoCombinadoDoAcesso.De(decisoes);
    }

    private static async Task<List<DecisaoDeAcesso>> AvaliarAteDecidirAsync(
        IVerificadorDeAcesso verificador, IReadOnlyList<PermissaoSelecao> permissoes, ResourceContext resource,
        CancellationToken cancellationToken)
    {
        List<DecisaoDeAcesso> decisoes = [];
        foreach (PermissaoSelecao permissao in permissoes)
        {
            decisoes.Add(await verificador.AvaliarAsync(permissao.Requisito, resource, cancellationToken).ConfigureAwait(false));
            if (DesfechoCombinadoDoAcesso.De(decisoes) is not (ResultadoDoAcesso.Negado or ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente))
            {
                break;
            }
        }

        return decisoes;
    }

    /// <summary>
    /// Decide o acesso à banca na unidade que cuida dela na versão publicada vigente: as ações de compor a banca seguem a unidade
    /// que a etapa declara e, sem ela, a da fase. Preserva a recusa do recurso solicitado. A fase ou a etapa que não se resolve é negada sem consultar o ponto de decisão.
    /// </summary>
    public static async Task<Result> ExigirNaBancaAsync(
        (IVerificadorDeAcesso Verificador, IUnidadeDasBancasNaVersaoVigente Fases) acesso,
        (Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId) banca,
        PermissaoSelecao permissao, DomainError naoEncontrado, CancellationToken cancellationToken)
    {
        UnidadeDaFase? fase = banca.EtapaId is Guid etapa
            ? await acesso.Fases.DaEtapaAsync(banca.ProcessoId, etapa, cancellationToken).ConfigureAwait(false)
            : await acesso.Fases.DaFaseAsync(banca.ProcessoId, banca.FaseId, cancellationToken).ConfigureAwait(false);
        ResultadoDoAcesso decisao = await ExigirNaBancaDaFaseAsync(acesso.Verificador, fase, banca, permissao, cancellationToken).ConfigureAwait(false);

        return decisao == ResultadoDoAcesso.Permitido
            ? Result.Success()
            : Result.Failure(RecusaOuNaoEncontrado(decisao, naoEncontrado));
    }

    /// <summary>
    /// Pergunta se a pessoa poderia exercer a ação da fase na unidade dela, sem registrar nada: serve a mostrar ou
    /// filtrar o que ela pode fazer, e quem entrega dado decide por <see cref="ExigirNaFaseAsync"/>.
    /// </summary>
    public static async Task<ResultadoDoAcesso> PodeNaFaseAsync(
        IVerificadorDeAcesso verificador,
        IUnidadeDaFaseNaVersaoVigente fases,
        Guid processoId,
        Guid faseId,
        PermissaoSelecao permissao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(fases);

        UnidadeDaFase? fase = await fases.DaFaseAsync(processoId, faseId, cancellationToken).ConfigureAwait(false);
        return fase is null
            ? ResultadoDoAcesso.Negado
            : await verificador.PodeAsync(permissao.Requisito, ResourceDaFase(fase, processoId), cancellationToken).ConfigureAwait(false);
    }

    private static async Task<ResultadoDoAcesso> ExigirNaBancaDaFaseAsync(
        IVerificadorDeAcesso verificador,
        UnidadeDaFase? fase,
        (Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId) banca,
        PermissaoSelecao permissao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);

        return fase is null || BancaDaFase(fase, banca.ProcessoId, banca.BancaId, ClassificacaoDeProtecao.Interno) is not { IsSuccess: true } resource
            ? ResultadoDoAcesso.Negado
            : await verificador.ExigirAsync(permissao.Requisito, resource.Value!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Decide na unidade que conduz a fase. Sem fase não há unidade em que decidir: nega, e nada se consulta nem se registra.
    /// </summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    internal static async Task<ResultadoDoAcesso> ExigirNaUnidadeDaFaseAsync(
        IVerificadorDeAcesso verificador,
        UnidadeDaFase? fase,
        Guid processoId,
        PermissionRequirement permissao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);

        return fase is null
            ? ResultadoDoAcesso.Negado
            : await verificador.ExigirAsync(permissao, ResourceDaFase(fase, processoId), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Decide a leitura do processo: o que já saiu de rascunho é aberto a qualquer pessoa, inclusive sem identificação,
    /// e não registra decisão; o rascunho só abre com <see cref="PermissaoSelecao.ProcessosConfigurar"/> na unidade
    /// dona. O processo que não existe nunca é permitido, e a resposta é a de quem não pode ler.
    /// </summary>
    public static async Task<ResultadoDoAcesso> VerificarLeituraAsync(
        IVerificadorDeAcesso verificador,
        IProcessoSeletivoRepository processos,
        Guid processoId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(processos);

        EstadoDoProcesso? estado = await processos.ObterEstadoAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (estado is { LeituraAberta: true })
        {
            return ResultadoDoAcesso.Permitido;
        }

        return await ExigirNaUnidadeAsync(
                verificador, estado?.UnidadeId, PermissaoSelecao.ProcessosConfigurar,
                unidade => ResourceDoProcesso(unidade, processoId), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Se quem lê configura o processo na unidade dona: o que separa o administrativo do que é público.</summary>
    public static async Task<bool> ConfiguraAsync(
        IVerificadorDeAcesso verificador, Guid unidadeId, Guid? processoId, CancellationToken cancellationToken) =>
        await PodeNaUnidadeAsync(
                verificador, unidadeId, PermissaoSelecao.ProcessosConfigurar, unidade => ResourceDoProcesso(unidade, processoId),
                cancellationToken)
            .ConfigureAwait(false) == ResultadoDoAcesso.Permitido;

    /// <summary>
    /// As unidades das concessões da pessoa em que o ponto de decisão permite configurar. As concessões só indicam onde
    /// olhar; escopo, vigência e código da permissão são regras da decisão, que cada unidade candidata consulta. É
    /// pergunta de capacidade: não registra acesso.
    /// </summary>
    public static async Task<Guid[]> UnidadesOndeQuemConsultaConfiguraAsync(
        IVerificadorDeAcesso verificador, IConcessoesAtivasDoSujeito concessoes, IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(concessoes);
        ArgumentNullException.ThrowIfNull(userContext);
        if (!userContext.IsAuthenticated
            || UsuarioRef.From(userContext.Issuer ?? string.Empty, userContext.UserId ?? string.Empty) is not { IsSuccess: true } usuario)
        {
            return [];
        }

        IReadOnlyList<ConcessaoAtiva> ativas = await concessoes.ListarAsync(usuario.Value!, cancellationToken).ConfigureAwait(false);
        return await UnidadesOndeConfiguraAsync(verificador, ativas, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>As unidades concedidas em que a pessoa pode configurar processos, sem registrar acesso.</summary>
    public static async Task<Guid[]> UnidadesOndeConfiguraAsync(
        IVerificadorDeAcesso verificador, IEnumerable<ConcessaoAtiva> concessoes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(concessoes);
        List<Guid> permitidas = [];
        foreach (Guid unidade in concessoes.Where(static c => c.UnidadeId is not null).Select(static c => c.UnidadeId!.Value).Distinct())
        {
            if (await ConfiguraAsync(verificador, unidade, processoId: null, cancellationToken).ConfigureAwait(false))
            {
                permitidas.Add(unidade);
            }
        }

        return [.. permitidas];
    }

    /// <summary>
    /// A recusa do processo que não existe e a de quem não o alcança: a mesma, para o acesso negado não revelar que o
    /// processo existe. Não cita o identificador, e é a única definição deste erro.
    /// </summary>
    public static DomainError NaoEncontrado() =>
        new("ProcessoSeletivo.NaoEncontrado", "Processo seletivo não encontrado.");

    /// <summary>
    /// Confere <see cref="PermissaoSelecao.ProcessosConfigurar"/> na unidade que o processo carregado tem agora. O filtro
    /// da rota decidiu sobre a unidade que a linha tinha antes do handler; se ela mudou nesse intervalo, esta conferência
    /// impede que a autorização obsoleta alcance o conteúdo. A recusa é a do filtro: <c>404</c> para quem não tem a
    /// permissão na unidade atual, e as demais recusas de <see cref="Recusa"/>.
    /// </summary>
    public static Task<Result> ExigirConfigurarNaUnidadeAtualAsync(
        IVerificadorDeAcesso verificador, Guid unidadeId, Guid processoId, CancellationToken cancellationToken) =>
        ExigirNaUnidadeAtualAsync(verificador, PermissaoSelecao.ProcessosConfigurar, unidadeId, processoId, cancellationToken);

    /// <summary>
    /// Confere <paramref name="permissao"/> na unidade que o processo ou o rascunho carregado tem agora, com a mesma
    /// recusa de <see cref="ExigirConfigurarNaUnidadeAtualAsync"/>: serve a quem reconfere sob o bloqueio uma permissão
    /// que não é a de configurar, como a de publicar.
    /// </summary>
    public static async Task<Result> ExigirNaUnidadeAtualAsync(
        IVerificadorDeAcesso verificador, PermissaoSelecao permissao, Guid unidadeId, Guid processoId, CancellationToken cancellationToken)
    {
        ResultadoDoAcesso acesso = await ExigirNaUnidadeAsync(
                verificador, unidadeId, permissao, unidade => ResourceDoProcesso(unidade, processoId), cancellationToken)
            .ConfigureAwait(false);

        return acesso == ResultadoDoAcesso.Permitido
            ? Result.Success()
            : Result.Failure(RecusaOuNaoEncontrado(acesso, NaoEncontrado()));
    }

    /// <summary>O erro da porta que oculta a ausência de permissão.</summary>
    public static DomainError RecusaOuNaoEncontrado(ResultadoDoAcesso resultado, DomainError naoEncontrado) =>
        RecusaDoAcesso.Para(resultado, resultado is ResultadoDoAcesso.IdentidadeIncompleta or ResultadoDoAcesso.Impedido
            ? Recusa(resultado) : naoEncontrado);

    /// <summary>O erro com que um handler recusa o acesso que o ponto de decisão não permitiu.</summary>
    public static DomainError Recusa(ResultadoDoAcesso resultado) => RecusaDoAcesso.Para(resultado, resultado switch
    {
        ResultadoDoAcesso.IdentidadeIncompleta => new DomainError(
            ProcessoSeletivoErrorCodes.IdentidadeIncompleta,
            "O token não identifica o solicitante por completo; autentique-se de novo."),
        ResultadoDoAcesso.Impedido => ImpedidoPorInscricao,
        _ => new DomainError(
            ProcessoSeletivoErrorCodes.SemPermissaoNaUnidade,
            "Token autenticado, mas sem permissão para esta operação na unidade."),
    });

    /// <summary>
    /// A recusa de quem tem a permissão mas está inscrito no processo. Orienta a operação por outra pessoa da equipe e
    /// não cita a inscrição: a mensagem não revela dado da candidatura.
    /// </summary>
    public static DomainError ImpedidoPorInscricao { get; } = new(
        ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso,
        "Você não pode atuar neste processo seletivo. Peça a outra pessoa da equipe que realize a operação.");
}
