namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

/// <summary>
/// O contexto em que a banca atua num ato: a versão da configuração que o rege, a fase com a unidade que a conduz
/// nessa versão e os vínculos da banca. A decisão de acesso e o ato leem a mesma versão, e quem grava a confronta com a
/// versão vigente depois de bloquear o processo.
/// </summary>
/// <param name="VersaoConfiguracaoId">A versão da configuração publicada vigente que resolveu a banca.</param>
/// <param name="Fase">A fase da banca e a unidade que a conduz na versão.</param>
/// <param name="Vinculos">A fase, a banca, quando a banca é de uma etapa, a etapa, e a versão em que o lugar da banca vale.</param>
public sealed record AtoAutorizadoDaBanca
{
    internal AtoAutorizadoDaBanca(Guid versaoConfiguracaoId, UnidadeDaFase fase, Guid tipoFaseOrigemId, VinculosDaBanca vinculos)
    {
        VersaoConfiguracaoId = versaoConfiguracaoId;
        Fase = fase;
        TipoFaseOrigemId = tipoFaseOrigemId;
        Vinculos = vinculos;
    }

    public Guid VersaoConfiguracaoId { get; }

    public UnidadeDaFase Fase { get; }

    /// <summary>O tipo da fase da banca, o mesmo em todas as versões, que identifica a fase onde o ato é gravado.</summary>
    public Guid TipoFaseOrigemId { get; }

    public VinculosDaBanca Vinculos { get; }

    /// <summary>Se a banca de etapa que analisa cadastros decide por votação na versão da configuração que resolveu o ato.</summary>
    internal bool DecidePorVotacao { get; init; }

    /// <summary>Se, na versão que resolveu o ato, uma só pessoa decide o recurso nesta banca, sem votação.</summary>
    internal bool UmaSoPessoaDecide { get; init; }

    /// <summary>De onde vem o ato, para quem o grava: a fase, a versão da configuração e a banca em que o acesso foi decidido.</summary>
    public OrigemDoAtoDaBanca Origem => new(TipoFaseOrigemId, VersaoConfiguracaoId, Vinculos.BancaId);

    /// <summary>
    /// A recusa de quem grava ou lê quando a versão vigente já não é a que autorizou o ato: uma retificação passou a vigorar
    /// depois da decisão de acesso, e a banca ou a unidade podem ser outras.
    /// </summary>
    internal static DomainError ConfiguracaoMudou { get; } = new(
        AtoDaBancaErrorCodes.ConfiguracaoMudou,
        "A configuração do processo mudou depois que o acesso foi conferido. Repita a operação.");

    internal DomainError? RecusaPorConfiguracaoAlterada(Guid versaoVigenteId) =>
        versaoVigenteId == VersaoConfiguracaoId ? null : ConfiguracaoMudou;

    internal static DomainError DesignacaoMudou { get; } = new(
        AtoDaBancaErrorCodes.DesignacaoMudou,
        "A designação na banca mudou antes de a operação ser registrada.");

    /// <summary>
    /// O recurso sobre o qual a permissão do ato se decide: a banca da fase, na unidade que conduz a fase, com a classe de
    /// proteção que a própria permissão declara.
    /// </summary>
    public Result<ResourceContext> Recurso(Guid processoId, ClassificacaoDeProtecao classe) =>
        AcessoAoProcesso.BancaDaFase(
            Fase, processoId, Vinculos.BancaId, classe, Vinculos.EtapaId, VersaoConfiguracaoId);

    /// <summary>
    /// A banca do ato para a etapa da nota, ou nulo quando a configuração não a resolve ou a fase não tem unidade.
    /// </summary>
    internal static AtoAutorizadoDaBanca? DaConsultaAoInep(ConfiguracaoVigente vigente, Guid etapaDaNotaId)
    {
        ArgumentNullException.ThrowIfNull(vigente);

        return DaConsultaAoInep(vigente.VersaoConfiguracaoId, vigente.Configuracao, etapaDaNotaId);
    }

    /// <summary>
    /// A banca do ato para a etapa da nota, na configuração já lida da versão dada.
    /// </summary>
    internal static AtoAutorizadoDaBanca? DaConsultaAoInep(
        Guid versaoConfiguracaoId, ConfiguracaoPublicada configuracao, Guid etapaDaNotaId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return ResolvedorDaBancaDaConsultaDoInep.Resolver(configuracao, etapaDaNotaId) is { } banca
            ? Montar(versaoConfiguracaoId, configuracao, banca.FaseId, banca.BancaId, banca.EtapaId)
            : null;
    }

    /// <summary>
    /// Os contextos elegíveis do processo para os atos do INEP, um por banca que alguma etapa da configuração aponta para
    /// consultar o INEP: onde a pessoa pode atuar, sem apontar edição, etapa ou ocorrência.
    /// </summary>
    internal static IReadOnlyList<AtoAutorizadoDaBanca> ContextosDaConsultaAoInep(ConfiguracaoVigente vigente)
    {
        ArgumentNullException.ThrowIfNull(vigente);

        return [.. ResolvedorDaBancaDaConsultaDoInep.DasFasesQueConsultamOInep(vigente.Configuracao)
            .Select(banca => Montar(vigente.VersaoConfiguracaoId, vigente.Configuracao, banca.FaseId, banca.BancaId, banca.EtapaId))
            .OfType<AtoAutorizadoDaBanca>()];
    }

    internal static AtoAutorizadoDaBanca? DaHomologacao(ConfiguracaoVigente vigente, Guid faseId, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return ContextosDaHomologacao(vigente).FirstOrDefault(ato => ato.Fase.FaseId == faseId && ato.Vinculos.BancaId == bancaId);
    }

    internal static IReadOnlyList<AtoAutorizadoDaBanca> ContextosDaHomologacao(ConfiguracaoVigente vigente)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return ContextosDaDecisao(vigente, TipoMotivoDeDecisao.HomologacaoDasInscricoes, static fase => fase.RegraDeHomologacao is not null);
    }

    /// <summary>A banca de etapa que avalia cadastros, ou nulo quando ela não está na fase e na etapa ou não os avalia.</summary>
    internal static AtoAutorizadoDaBanca? DaAvaliacaoDosCadastros(ConfiguracaoVigente vigente, Guid faseId, Guid etapaId, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return NoLugar(DasBancasDeEtapa(vigente, BancaQueAnalisaCadastros.QueDistribuem(vigente.Configuracao)), faseId, etapaId, bancaId);
    }

    /// <summary>A banca de etapa que lê cadastros, ou nulo quando ela não está na fase e na etapa ou não os lê.</summary>
    internal static AtoAutorizadoDaBanca? DaLeituraDosCadastros(ConfiguracaoVigente vigente, Guid faseId, Guid etapaId, Guid bancaId) =>
        NoLugar(ContextosDaLeituraDosCadastros(vigente), faseId, etapaId, bancaId);

    /// <summary>
    /// A banca de etapa que analisa cadastros, por ato individual ou por votação, ou nulo quando ela não está na fase e na etapa ou não os analisa.
    /// </summary>
    internal static AtoAutorizadoDaBanca? DaAnaliseDosCadastros(ConfiguracaoVigente vigente, Guid faseId, Guid etapaId, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return NoLugar(DasBancasDeEtapa(vigente, BancaQueAnalisaCadastros.QueAnalisam(vigente.Configuracao)), faseId, etapaId, bancaId);
    }

    /// <summary>Os atos das bancas de etapa que leem cadastros, um por banca.</summary>
    internal static IReadOnlyList<AtoAutorizadoDaBanca> ContextosDaLeituraDosCadastros(ConfiguracaoVigente vigente)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return DasBancasDeEtapa(vigente, BancaQueAnalisaCadastros.QueLeem(vigente.Configuracao));
    }

    /// <summary>Os contextos das bancas de etapa que fazem a avaliação biopsicossocial, um por banca.</summary>
    internal static IReadOnlyList<AtoAutorizadoDaBanca> ContextosDaAvaliacaoBiopsicossocial(ConfiguracaoVigente vigente)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return DasBancasDeEtapa(vigente, BancaQueAnalisaCadastros.QueFazemAvaliacaoBiopsicossocial(vigente.Configuracao));
    }

    private static IReadOnlyList<AtoAutorizadoDaBanca> DasBancasDeEtapa(ConfiguracaoVigente vigente, IEnumerable<BancaDaEtapa> daEtapa)
    {
        ConfiguracaoPublicada configuracao = vigente.Configuracao;
        BancasResolvidasDaConfiguracao bancas = BancasResolvidasDaConfiguracao.Das(configuracao);
        return [.. from banca in daEtapa
                   let lugar = bancas.Buscar(banca.Id)
                   where lugar is not null
                   let ato = Montar(vigente.VersaoConfiguracaoId, configuracao, lugar.FaseId, lugar.BancaId, lugar.EtapaId)
                   where ato is not null
                   select ato with { DecidePorVotacao = BancaQueAnalisaCadastros.DecidePorVotacao(banca) }];
    }

    /// <summary>
    /// A banca que avalia a classificação na fase ou numa etapa dela, ou nulo quando ela não existe ali. A fase não precisa ter começado:
    /// a banca trabalha antes da publicação do resultado.
    /// </summary>
    internal static AtoAutorizadoDaBanca? DaClassificacao(ConfiguracaoVigente vigente, Guid faseId, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return ContextosDaClassificacao(vigente).FirstOrDefault(ato => ato.Fase.FaseId == faseId && ato.Vinculos.BancaId == bancaId);
    }

    /// <summary>As bancas que avaliam a classificação, em qualquer fase, tenha ou não começado.</summary>
    internal static IReadOnlyList<AtoAutorizadoDaBanca> ContextosDaClassificacao(ConfiguracaoVigente vigente)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return ContextosDaDecisao(vigente, TipoMotivoDeDecisao.Classificacao, static _ => true);
    }

    private static AtoAutorizadoDaBanca? NoLugar(IReadOnlyList<AtoAutorizadoDaBanca> atos, Guid faseId, Guid etapaId, Guid bancaId) =>
        atos.FirstOrDefault(ato => ato.Fase.FaseId == faseId && ato.Vinculos.EtapaId == etapaId && ato.Vinculos.BancaId == bancaId);

    /// <summary>A banca de etapa em que se assume cadastro, ou nulo quando ela não está na fase e na etapa ou ninguém assume nela.</summary>
    internal static AtoAutorizadoDaBanca? DeQuemAssumeCadastro(ConfiguracaoVigente vigente, Guid faseId, Guid etapaId, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return NoLugar(DasBancasDeEtapa(vigente, BancaEmQueSeAssumeCadastro.Das(vigente.Configuracao)), faseId, etapaId, bancaId);
    }

    /// <summary>
    /// A banca de etapa que marca sessões, ou nulo quando ela não está na fase e na etapa ou não recebe convocados. Não exige a forma da
    /// sessão: uma retificação pode retirá-la, e as sessões das chamadas anteriores continuam acessíveis.
    /// </summary>
    internal static AtoAutorizadoDaBanca? DaAgendaDasBancas(ConfiguracaoVigente vigente, Guid faseId, Guid etapaId, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return BancaComSessoes.NaConfiguracao(vigente.Configuracao, bancaId) is { } daEtapa
            ? NoLugar(DasBancasDeEtapa(vigente, [daEtapa]), faseId, etapaId, bancaId)
            : null;
    }

    /// <summary>
    /// As bancas de etapa da versão vigente que recebem convocados. A forma da sessão não é exigida aqui: uma chamada anterior pode seguir a
    /// versão que a declara.
    /// </summary>
    internal static IReadOnlyList<AtoAutorizadoDaBanca> ContextosDaAgendaDasBancas(ConfiguracaoVigente vigente)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        return DasBancasDeEtapa(vigente, BancaComSessoes.QueRecebemConvocados(vigente.Configuracao));
    }

    internal static AtoAutorizadoDaBanca? DoRecurso(
        ConfiguracaoVigente vigente, IReadOnlySet<Guid> bancasComRecursoPendente, Guid faseId, Guid bancaId) =>
        ContextosDoRecurso(vigente, bancasComRecursoPendente).FirstOrDefault(ato => ato.Fase.FaseId == faseId && ato.Vinculos.BancaId == bancaId);

    /// <summary>
    /// Os atos de julgamento de recurso: um por banca que julga o recurso de algum item na configuração vigente e um por banca
    /// que ainda tem recurso pendente, mesmo que a configuração vigente já indique outra para os recursos novos. Tudo vem da
    /// configuração vigente, e a banca que não está nela não tem ato.
    /// </summary>
    internal static IReadOnlyList<AtoAutorizadoDaBanca> ContextosDoRecurso(ConfiguracaoVigente vigente, IReadOnlySet<Guid> bancasComRecursoPendente)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        ArgumentNullException.ThrowIfNull(bancasComRecursoPendente);
        ConfiguracaoPublicada configuracao = vigente.Configuracao;
        BancasResolvidasDaConfiguracao bancas = BancasResolvidasDaConfiguracao.Das(configuracao);
        HashSet<Guid> semVotacao = [.. BancasDeclaradasNaConfiguracao.Das(configuracao)
            .Where(static banca => banca.SemVotacaoDoRecurso).Select(static banca => banca.Id)];
        return [.. IdsDasBancasQueJulgamRecurso(configuracao).Union(bancasComRecursoPendente).Select(bancas.Buscar)
            .OfType<BancaResolvida>()
            .Select(banca => Montar(vigente.VersaoConfiguracaoId, configuracao, banca.FaseId, banca.BancaId, banca.EtapaId))
            .OfType<AtoAutorizadoDaBanca>()
            .Select(ato => ato with { UmaSoPessoaDecide = semVotacao.Contains(ato.Vinculos.BancaId) })];
    }

    private static IEnumerable<Guid> IdsDasBancasQueJulgamRecurso(ConfiguracaoPublicada configuracao) =>
        QuemJulgaORecurso.BancasQueJulgam(QuemJulgaORecurso.Itens(
            CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases), EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas)))
            .Select(static banca => banca.Id);

    private static IReadOnlyList<AtoAutorizadoDaBanca> ContextosDaDecisao(
        ConfiguracaoVigente vigente, TipoMotivoDeDecisao tipo, Func<FaseCronograma, bool> faseDecide)
    {
        ConfiguracaoPublicada configuracao = vigente.Configuracao;
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas);
        return [.. configuracao.Cronograma.CronogramaFases.Where(faseDecide)
            .SelectMany(fase => BancasDaDecisao(vigente.VersaoConfiguracaoId, configuracao, fase, etapas, tipo))];
    }

    private static IEnumerable<AtoAutorizadoDaBanca> BancasDaDecisao(
        Guid versaoId, ConfiguracaoPublicada configuracao, FaseCronograma fase, EtapasDoProcesso etapas, TipoMotivoDeDecisao tipo)
    {
        HashSet<ChaveLocal> chaves = BancasQueAvaliamADecisao.Da(fase.Declaracao(), etapas, tipo)
            .Select(static banca => banca.Chave).ToHashSet();
        IEnumerable<Guid> ids = fase.BancasRequeridas.Where(banca => chaves.Contains(banca.Chave)).Select(static banca => banca.Id)
            .Concat(configuracao.Avaliacao.Etapas.Where(etapa => string.Equals(etapa.FaseCodigo, fase.Codigo, StringComparison.Ordinal))
                .SelectMany(etapa => etapa.Bancas.Where(banca => chaves.Contains(banca.Chave)).Select(static banca => banca.Id)));
        BancasResolvidasDaConfiguracao bancas = BancasResolvidasDaConfiguracao.Das(configuracao);
        return ids.Distinct().Select(bancas.Buscar)
            .Where(banca => banca is not null && banca.FaseId == fase.Id)
            .Select(banca => Montar(versaoId, configuracao, banca!.FaseId, banca.BancaId, banca.EtapaId))
            .OfType<AtoAutorizadoDaBanca>();
    }

    private static AtoAutorizadoDaBanca? Montar(Guid versaoConfiguracaoId, ConfiguracaoPublicada configuracao, Guid faseId, Guid bancaId, Guid? etapaId)
    {
        FaseCronograma? fase = configuracao.Cronograma.CronogramaFases.FirstOrDefault(candidata => candidata.Id == faseId);
        Guid? declarada = configuracao.Avaliacao.Etapas.FirstOrDefault(etapa => etapa.Id == etapaId)?.UnidadeDasBancas?.OrigemId;
        Result<VinculosDaBanca> vinculos = VinculosDaBanca.From(faseId, bancaId, etapaId, versaoConfiguracaoId);

        return fase is not null && vinculos.IsSuccess
            && UnidadeQueCuidaDasBancas.Da(faseId, fase.UnidadeResponsavel?.OrigemId, declarada) is { } unidade
            ? new(versaoConfiguracaoId, unidade, fase.TipoFaseOrigemId, vinculos.Value!)
            : null;
    }
}
