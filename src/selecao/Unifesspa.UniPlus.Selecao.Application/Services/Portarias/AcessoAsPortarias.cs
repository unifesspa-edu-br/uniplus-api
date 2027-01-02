namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A portaria vale para análises, e cada análise é de uma unidade: quem pede alcança a portaria pelas análises em que tem a
/// permissão. As análises e a unidade de cada uma vêm da versão publicada vigente.
/// </summary>
public sealed class AcessoAsPortarias(
    IVerificadorDeAcesso verificador,
    IUnidadeDasBancasNaVersaoVigente unidades,
    ConfiguracaoVigenteDoProcesso configuracaoVigente,
    IPortariaDeDesignacaoRepository portarias,
    TimeProvider relogio)
{
    /// <summary>Recusa quando a pessoa não tem a permissão em nenhuma análise do processo.</summary>
    internal async Task<Result<AnalisesComAcesso>> AbrirAsync(Guid processoId, PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AnaliseDoProcesso>> lidas = await LerAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure)
        {
            return Result<AnalisesComAcesso>.Failure(lidas.Error!);
        }

        (IReadOnlyList<AnaliseDoProcesso> escolhidas, DecisaoDeAcesso? primeira) = await ExigenciaEmAlgumRecurso
            .DecidirPermitidasRegistrandoRecusasAsync(verificador, Alternativas(processoId, lidas.Value!, permissao), cancellationToken)
            .ConfigureAwait(false);

        return escolhidas.Count > 0
            ? Result<AnalisesComAcesso>.Success(new(lidas.Value!, escolhidas.Select(a => a.AnaliseId).ToHashSet()))
            : Result<AnalisesComAcesso>.Failure(RecusaPelaPrimeira(processoId, lidas.Value![0], primeira));
    }

    // A resposta é a da primeira análise do processo; sem unidade, ela não tem onde decidir e o processo responde como não encontrado.
    private static DomainError RecusaPelaPrimeira(Guid processoId, AnaliseDoProcesso analise, DecisaoDeAcesso? primeiraAvaliada) =>
        AcessoAoProcesso.RecusaOuNaoEncontrado(
            Resource(processoId, analise) is null || primeiraAvaliada is null ? ResultadoDoAcesso.Negado : primeiraAvaliada.Resultado,
            AcessoAoProcesso.NaoEncontrado());

    private static IEnumerable<(AnaliseDoProcesso Item, PermissionRequirement Requisito, ResourceContext Recurso)> Alternativas(
        Guid processoId, IReadOnlyList<AnaliseDoProcesso> analises, PermissaoSelecao permissao) =>
        from analise in analises
        let recurso = Resource(processoId, analise)
        where recurso is not null
        select (analise, permissao.Requisito, recurso);

    /// <summary>
    /// Abre a portaria para quem vai tratar das pessoas dela: a permissão de designar na unidade de uma das análises a que ela
    /// se aplica. Portaria só de outra unidade responde como não encontrada.
    /// </summary>
    /// <remarks>
    /// Da portaria dividida entre unidades vêm só as pessoas das análises em que quem pede tem a permissão. Quem grava
    /// relê a portaria inteira sob trava, porque nela a pessoa não consta duas vezes.
    /// </remarks>
    internal async Task<Result<PortariaAberta>> AbrirPortariaAsync(Guid processoId, Guid portariaId, CancellationToken cancellationToken)
    {
        Result<AnalisesComAcesso> alcancada = await AlcancarPortariaAsync(processoId, portariaId, cancellationToken)
            .ConfigureAwait(false);

        return alcancada.IsFailure
            ? Result<PortariaAberta>.Failure(alcancada.Error!)
            : await CarregarPortariaAsync(processoId, portariaId, alcancada.Value!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Confere, sem ler as pessoas, que quem pede alcança a portaria.</summary>
    internal async Task<Result<AnalisesComAcesso>> AlcancarPortariaAsync(
        Guid processoId, Guid portariaId, CancellationToken cancellationToken)
    {
        Result<AnalisesComAcesso> aberto = await AbrirAsync(processoId, PermissaoSelecao.BancasDesignar, cancellationToken)
            .ConfigureAwait(false);
        if (aberto.IsFailure)
        {
            return aberto;
        }

        return await AlcancaAsync(processoId, portariaId, aberto.Value!.Permitidas, cancellationToken).ConfigureAwait(false)
            ? aberto
            : Result<AnalisesComAcesso>.Failure(PortariaErrors.NaoEncontrada());
    }

    /// <summary>Carrega a portaria já alcançada, só com as pessoas das análises permitidas.</summary>
    internal async Task<Result<PortariaAberta>> CarregarPortariaAsync(
        Guid processoId, Guid portariaId, AnalisesComAcesso aberto, CancellationToken cancellationToken)
    {
        PortariaDeDesignacao? portaria = await portarias
            .ObterComPessoasDasAnalisesAsync(processoId, portariaId, aberto.Permitidas, cancellationToken)
            .ConfigureAwait(false);

        return portaria is null || aberto.PelaQualAlcanca(portaria) is null
            ? Result<PortariaAberta>.Failure(PortariaErrors.NaoEncontrada())
            : await ExigirNaPortariaAsync(processoId, aberto, portaria, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Se a portaria se aplica a alguma das análises permitidas, sem ler as pessoas dela.</summary>
    internal async Task<bool> AlcancaAsync(
        Guid processoId, Guid portariaId, IReadOnlySet<Guid> permitidas, CancellationToken cancellationToken) =>
        permitidas.Count > 0
        && (await portarias.ListarAnalisesAsync(processoId, portariaId, cancellationToken).ConfigureAwait(false))
            .Any(permitidas.Contains);

    private async Task<Result<PortariaAberta>> ExigirNaPortariaAsync(
        Guid processoId, AnalisesComAcesso aberto, PortariaDeDesignacao portaria, CancellationToken cancellationToken)
    {
        AnaliseDoProcesso analise = aberto.PelaQualAlcanca(portaria)!;
        Result permitido = await ExigirAsync(processoId, [analise], PermissaoSelecao.BancasDesignar, cancellationToken).ConfigureAwait(false);

        return permitido.IsFailure
            ? Result<PortariaAberta>.Failure(permitido.Error!)
            : Result<PortariaAberta>.Success(new(portaria, aberto));
    }

    /// <summary>
    /// Abre a pessoa da portaria para quem cuida dela: a permissão de designar na unidade da análise pela qual ela foi
    /// incluída. Pessoa de outra unidade responde como não encontrada.
    /// </summary>
    internal async Task<Result<PessoaAberta>> AbrirPessoaAsync(
        Guid processoId, Guid portariaId, Guid pessoaId, CancellationToken cancellationToken)
    {
        Result<PortariaAberta> aberta = await AbrirPortariaAsync(processoId, portariaId, cancellationToken).ConfigureAwait(false);
        if (aberta.IsFailure)
        {
            return Result<PessoaAberta>.Failure(aberta.Error!);
        }

        PessoaDaPortaria? pessoa = aberta.Value!.Portaria.Pessoas.FirstOrDefault(p => p.Id == pessoaId);
        return pessoa is null || !aberta.Value.Acesso.Permitidas.Contains(pessoa.AnaliseId)
            ? Result<PessoaAberta>.Failure(PortariaErrors.PessoaNaoEncontrada())
            : await ExigirNaPessoaAsync(processoId, aberta.Value, pessoa, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PessoaAberta>> ExigirNaPessoaAsync(
        Guid processoId, PortariaAberta aberta, PessoaDaPortaria pessoa, CancellationToken cancellationToken)
    {
        AnaliseDoProcesso analise = aberta.Acesso.Informadas([pessoa.AnaliseId])[0];
        Result permitido = await ExigirAsync(processoId, [analise], PermissaoSelecao.BancasDesignar, cancellationToken)
            .ConfigureAwait(false);

        return permitido.IsFailure
            ? Result<PessoaAberta>.Failure(permitido.Error!)
            : Result<PessoaAberta>.Success(new(aberta.Portaria, pessoa, analise, aberta.Acesso.Todas));
    }

    /// <summary>
    /// A pessoa relida depois da trava tem de estar na análise em que o acesso foi autorizado: entre uma coisa e outra ela
    /// pode ter sido retirada e incluída por outra unidade. Mudou a análise, o pedido é repetido.
    /// </summary>
    internal static Result ConferirRelida(PessoaAberta autorizada, PessoaDaPortaria? relida) =>
        relida is null ? Result.Failure(PortariaErrors.PessoaNaoEncontrada())
        : relida.AnaliseId == autorizada.Analise.AnaliseId ? Result.Success()
        : Result.Failure(PortariaErrors.PessoaMudou());

    /// <summary>
    /// Entrega o documento sensível da pessoa: exige também a permissão de consultá-lo na unidade da análise e registra a
    /// leitura da pessoa antes da resposta.
    /// </summary>
    internal Task<Result> ExigirDocumentoAsync(Guid processoId, PessoaAberta aberta, CancellationToken cancellationToken) =>
        RegistrarPessoasAsync(
            PermissaoSelecao.DocumentosSensiveisConsultar, processoId, aberta.Analise, [aberta.Pessoa.Id], cancellationToken);

    /// <summary>
    /// Registra a leitura de cada pessoa, com a decisão de designar na unidade da análise dela, antes de os dados saírem.
    /// </summary>
    internal async Task<Result> RegistrarLeituraAsync(
        Guid processoId, AnalisesComAcesso aberto, IReadOnlyCollection<PessoaDaPortaria> pessoas, CancellationToken cancellationToken)
    {
        foreach (IGrouping<Guid, PessoaDaPortaria> daAnalise in pessoas.GroupBy(p => p.AnaliseId))
        {
            Result registrada = await RegistrarPessoasAsync(
                    PermissaoSelecao.BancasDesignar, processoId, aberto.Informadas([daAnalise.Key])[0],
                    [.. daAnalise.Select(p => p.Id)], cancellationToken)
                .ConfigureAwait(false);
            if (registrada.IsFailure)
            {
                return registrada;
            }
        }

        return Result.Success();
    }

    private async Task<Result> RegistrarPessoasAsync(
        PermissaoSelecao permissao, Guid processoId, AnaliseDoProcesso analise, IReadOnlyCollection<Guid> pessoas,
        CancellationToken cancellationToken)
    {
        DecisaoDeAcesso decisao = await verificador
            .AvaliarAsync(permissao.Requisito, Resource(processoId, analise), cancellationToken).ConfigureAwait(false);
        if (decisao is not DecisaoPermitida permitida)
        {
            await verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
            return Result.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(decisao.Resultado, AcessoAoProcesso.NaoEncontrado()));
        }

        await verificador.RegistrarParaCadaAsync(
            permitida, ResourceTiposSelecao.PessoaDaPortaria, pessoas, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return Result.Success();
    }

    /// <summary>Exige a permissão em cada uma das análises, com a decisão registrada.</summary>
    internal async Task<Result> ExigirAsync(
        Guid processoId, IReadOnlyCollection<AnaliseDoProcesso> analises, PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        foreach (AnaliseDoProcesso analise in analises)
        {
            ResultadoDoAcesso decisao = Resource(processoId, analise) is not { } resource
                ? ResultadoDoAcesso.Negado
                : await verificador.ExigirAsync(permissao.Requisito, resource, cancellationToken).ConfigureAwait(false);
            if (decisao != ResultadoDoAcesso.Permitido)
            {
                return Result.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(decisao, AcessoAoProcesso.NaoEncontrado()));
            }
        }

        return Result.Success();
    }

    /// <summary>As análises em que a pessoa tem a permissão, sem registrar decisão.</summary>
    internal async Task<HashSet<Guid>> PermitidasAsync(
        Guid processoId, IReadOnlyList<AnaliseDoProcesso> analises, PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        HashSet<Guid> permitidas = [];
        foreach (AnaliseDoProcesso analise in analises)
        {
            if (Resource(processoId, analise) is { } resource && await verificador.PodeAsync(permissao.Requisito, resource, cancellationToken).ConfigureAwait(false) == ResultadoDoAcesso.Permitido)
            {
                permitidas.Add(analise.AnaliseId);
            }
        }

        return permitidas;
    }

    private static ResourceContext? Resource(Guid processoId, AnaliseDoProcesso analise) =>
        analise.Unidade is { } unidade && AcessoAoProcesso.BancaDaFase(unidade, processoId, analise.AnaliseId, ClassificacaoDeProtecao.Interno) is { IsSuccess: true } resource
            ? resource.Value
            : null;

    private async Task<AnaliseDoProcesso> ComUnidadeAsync(Guid processoId, AnaliseDoProcesso analise, CancellationToken cancellationToken) =>
        analise with
        {
            Unidade = analise.EtapaId is Guid etapa
                ? await unidades.DaEtapaAsync(processoId, etapa, cancellationToken).ConfigureAwait(false)
                : await unidades.DaFaseAsync(processoId, analise.FaseId, cancellationToken).ConfigureAwait(false),
        };

    // Processo sem análise publicada responde como processo não encontrado: não há unidade contra a qual conferir a permissão.
    internal async Task<Result<IReadOnlyList<AnaliseDoProcesso>>> LerAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracaoVigente.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Result<IReadOnlyList<AnaliseDoProcesso>>.Failure(vigente.Error!);
        }

        List<AnaliseDoProcesso> analises = DaConfiguracao(vigente.Value!.Configuracao);
        return analises.Count == 0
            ? Result<IReadOnlyList<AnaliseDoProcesso>>.Failure(AcessoAoProcesso.NaoEncontrado())
            : Result<IReadOnlyList<AnaliseDoProcesso>>.Success(await ComUnidadesAsync(processoId, analises, cancellationToken).ConfigureAwait(false));
    }

    private async Task<List<AnaliseDoProcesso>> ComUnidadesAsync(Guid processoId, List<AnaliseDoProcesso> analises, CancellationToken cancellationToken)
    {
        for (int indice = 0; indice < analises.Count; indice++)
        {
            analises[indice] = await ComUnidadeAsync(processoId, analises[indice], cancellationToken).ConfigureAwait(false);
        }

        return analises;
    }

    internal static List<AnaliseDoProcesso> DaConfiguracao(ConfiguracaoPublicada configuracao) =>
        [.. configuracao.Cronograma.CronogramaFases
            .SelectMany(fase => AnaliseComBancas.Da(fase, configuracao).Select(analise => new AnaliseDoProcesso(
                analise.PrimeiraBancaId, fase.Id, analise.EtapaId, Nome(analise), analise.Tipo.Codigo, [.. analise.Bancas.Select(banca => banca.Id)])))];

    private static string Nome(AnaliseComBancas analise) =>
        $"{analise.Tipo.Nome} — {analise.NomeDaEtapa ?? analise.NomeDaFase}";
}

internal sealed record PortariaAberta(PortariaDeDesignacao Portaria, AnalisesComAcesso Acesso);

internal sealed record PessoaAberta(
    PortariaDeDesignacao Portaria, PessoaDaPortaria Pessoa, AnaliseDoProcesso Analise, IReadOnlyList<AnaliseDoProcesso> Analises);
