namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioDeDesignacaoParaAutorizacao(UniPlusDbContext contexto) : IAsyncDisposable
{
    internal static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    internal static readonly PessoaDaBanca Presidente = new("emissor", "presidente");
    internal static readonly PessoaDaBanca Vice = new("emissor", "vice");
    internal UniPlusDbContext Contexto { get; } = contexto;
    internal ConsultaDasDesignacoesNaBanca Consulta => new(Contexto, Lugares);
    internal LugarDaBancaNaVersao Lugares =>
        new(new ConfiguracaoVigenteDoProcesso(ProcessoSeletivoRepositoryDeTeste.Criar(Contexto), ExemploDeProcessoSeletivo.Registro));
    internal Guid ProcessoId { get; private set; }
    internal Guid VersaoId { get; private set; }

    /// <summary>A portaria de todas as bancas do processo; quem é designado consta nela, com o termo verificado.</summary>
    internal Guid PortariaId { get; private set; }

    internal VinculosDaBanca Banca { get; private set; } = null!;
    internal DesignacaoNaBanca Presidencia { get; private set; } = null!;
    internal DesignacaoNaBanca VicePresidencia { get; private set; } = null!;

    internal static async Task<CenarioDeDesignacaoParaAutorizacao> CriarAsync(ProcessoSeletivoDbFixture fixture, int diasDeVigencia = 10)
    {
        return await CriarAsync(fixture.CreateDbContext, diasDeVigencia);
    }

    internal static async Task<CenarioDeDesignacaoParaAutorizacao> DoProcessoPublicadoAsync(
        UniPlusDbContext contexto, Guid processoId, int diasDeVigencia = 3650)
    {
        Guid versaoId = await contexto.Set<VersaoConfiguracao>().Where(item => item.ProcessoSeletivoId == processoId)
            .Select(item => item.Id).SingleAsync();
        CenarioDeDesignacaoParaAutorizacao cenario = new(contexto) { ProcessoId = processoId, VersaoId = versaoId };
        await cenario.PrepararAsync(diasDeVigencia);
        return cenario;
    }

    /// <summary>O contexto do banco de um host de teste, com os interceptadores de exclusão lógica e de auditoria.</summary>
    internal static UniPlusDbContext CriarContexto(string connectionString)
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(connectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }

    /// <summary>
    /// O processo publicado com a banca da fase e a banca de entrevista da etapa (um titular na presidência, sem suplente) e, se pedido,
    /// a segunda banca da etapa: heteroidentificação, de 2 a 3 titulares, com vice-presidência e um suplente no máximo. Toda banca
    /// declara explicitamente a modalidade AC; os tipos diferentes dispensam competências distintas entre elas. O cenário que precisa de
    /// outra declaração na banca de entrevista a faz antes da publicação. A banca de entrevista decide por ato individual ou, quando se
    /// informa a regra, por votação. A regra com que a banca de recursos da fase delibera só se informa quando não é a de
    /// <see cref="BancasDeTeste.Regra()"/>.
    /// </summary>
    internal static async Task<CenarioDeDesignacaoParaAutorizacao> CriarAsync(Func<UniPlusDbContext> criarContexto, int diasDeVigencia = 10,
        bool comSegundaBancaDeEtapa = false, Action<BancaDaEtapa>? declararNaBancaDaEtapa = null, Action<ProcessoSeletivo>? declararNoProcesso = null,
        RegraDeDeliberacao? regraDaVotacao = null, (RegraDeDeliberacao? Recursos, RegraDeDeliberacao? Homologacao) regrasDaFase = default)
    {
        ProcessoSeletivo processo = ProcessoSeletivoPublicacaoSeeder.NovoProcessoConforme(
            "Designações", fase: ProcessoSeletivoPublicacaoSeeder.FaseDeResultadoFinal(regraDosRecursos: regrasDaFase.Recursos, regraDaHomologacao: regrasDaFase.Homologacao));
        DeclararModalidadesDaBancaDaFase(processo);
        DeclararBancasDaEtapa(processo, regraDaVotacao, comSegundaBancaDeEtapa, declararNaBancaDaEtapa);
        declararNoProcesso?.Invoke(processo);
        ProcessoSeletivoPublicacaoSeeder.Resultado publicado = await ProcessoSeletivoPublicacaoSeeder.PublicarAsync(criarContexto, processo);
        CenarioDeDesignacaoParaAutorizacao cenario = new(criarContexto()) { ProcessoId = publicado.ProcessoId, VersaoId = publicado.VersaoId };
        await cenario.PrepararAsync(diasDeVigencia);
        return cenario;
    }

    private static void DeclararBancasDaEtapa(ProcessoSeletivo processo, RegraDeDeliberacao? regraDaVotacao,
        bool comSegundaBancaDeEtapa, Action<BancaDaEtapa>? declararNaBancaDaEtapa)
    {
        BancaDaEtapa deEntrevista = BancaDaEtapaDeEntrevista(regraDaVotacao);
        BancaDaEtapa[] bancas = comSegundaBancaDeEtapa ? [deEntrevista, BancaDaEtapaDeHeteroidentificacao()] : [deEntrevista];
        declararNaBancaDaEtapa?.Invoke(bancas[0]);
        processo.Etapas.Single().DefinirBancas(bancas);
        Result resultado = processo.DefinirEtapas([.. processo.Etapas], ConferenciasComModalidadeAc(bancas.Select(b => b.Chave)));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        PublicoDasEtapasDeTeste.DeclararBancas(processo);
    }

    /// <summary>As mesmas designações sobre um processo que outro apoio já publicou, com uma única versão.</summary>
    internal static async Task<CenarioDeDesignacaoParaAutorizacao> SobrePublicadoAsync(UniPlusDbContext contexto, Guid processoId, int diasDeVigencia)
    {
        Guid versao = await contexto.Set<VersaoConfiguracao>().Where(v => v.ProcessoSeletivoId == processoId).Select(v => v.Id).SingleAsync();
        CenarioDeDesignacaoParaAutorizacao cenario = new(contexto) { ProcessoId = processoId, VersaoId = versao };
        await cenario.PrepararAsync(diasDeVigencia);
        return cenario;
    }

    private static void DeclararModalidadesDaBancaDaFase(ProcessoSeletivo processo)
    {
        ChaveLocal banca = processo.CronogramaFases.Single().BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.HomologacaoDasInscricoes).Chave;
        Result resultado = processo.DefinirCronogramaFases([.. processo.CronogramaFases], [], ConferenciasComModalidadeAc([banca]));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    internal static ConferenciasDasBancasPorChave ConferenciasComModalidadeAc(IEnumerable<ChaveLocal> chaves) =>
        new([.. chaves.Select(chave => new ConferenciaDaBancaDeclarada(chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.CreateVersion7())], []))]);

    private static BancaDaEtapa BancaDaEtapaDeEntrevista(RegraDeDeliberacao? regraDaVotacao) =>
        BancaDaEtapa.Criar(ChaveLocal.Criar("banca_etapa").Value!,
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista, Guid.CreateVersion7()),
            regraDaVotacao ?? RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
                ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!);

    private static BancaDaEtapa BancaDaEtapaDeHeteroidentificacao() =>
        BancaDaEtapa.Criar(ChaveLocal.Criar("banca_heteroidentificacao").Value!,
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Heteroidentificacao, Guid.CreateVersion7()),
            RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
                ModoDeDeliberacao.AtoIndividual.Codigo(), null, 1, new(null, null, null, null, null), new(2, 3), true)).Value!);

    private async Task PrepararAsync(int diasDeVigencia)
    {
        FaseCronograma fase = await FaseDaBancaAsync(TipoDeBanca.HomologacaoDasInscricoes);
        Banca = VinculosDaBanca.From(fase.Id, fase.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.HomologacaoDasInscricoes).Id).Value!;
        await CadastrarPortariaAsync();
        Presidencia = CriarDesignacao(Presidente, FuncaoNaBanca.Presidencia, diasDeVigencia);
        VicePresidencia = CriarDesignacao(Vice, FuncaoNaBanca.VicePresidencia, diasDeVigencia);
        Contexto.AddRange(Presidencia, VicePresidencia);
        await Contexto.SaveChangesAsync();
    }

    private async Task CadastrarPortariaAsync()
    {
        Guid[] analises = await Contexto.Set<IdentidadeDaBanca>().Where(b => b.ProcessoSeletivoId == ProcessoId).Select(b => b.Id).ToArrayAsync();
        PortariaId = (await PortariasNoBancoDeTeste.CadastrarAsync(Contexto, ProcessoId, "PORTARIA 1/2025", analises)).Id;
        await IncluirNaPortariaAsync(Presidente, Banca.BancaId);
        await IncluirNaPortariaAsync(Vice, Banca.BancaId);
    }

    internal async Task<PessoaDaPortaria> IncluirNaPortariaAsync(PessoaDaBanca pessoa, Guid? bancaId = null)
    {
        Guid? analiseId = bancaId is Guid banca ? await AnaliseDaBancaAsync(banca) : null;
        return await PortariasNoBancoDeTeste.IncluirAsync(Contexto, PortariaId, pessoa, analiseId);
    }

    private async Task<Guid> AnaliseDaBancaAsync(Guid bancaId)
    {
        Guid declarada = await BancaDeclaradaAsync(bancaId);
        Guid analiseId = await IdentificarAnaliseAsync(declarada);
        if (!await Contexto.Set<PortariaDeDesignacao>().AnyAsync(p => p.Id == PortariaId && p.Analises.Any(a => a.AnaliseId == analiseId)))
        {
            throw new InvalidOperationException("A análise da banca não consta na portaria.");
        }

        return analiseId;
    }

    private async Task<Guid> BancaDeclaradaAsync(Guid bancaId)
    {
        Guid? declarada = await Contexto.Set<IdentidadeDaBanca>()
            .Where(b => b.ProcessoSeletivoId == ProcessoId && b.Id == bancaId)
            .Select(b => (Guid?)(b.BancaDeOrigemId ?? b.Id)).SingleOrDefaultAsync();
        return declarada ?? throw new InvalidOperationException("A banca não foi encontrada no processo.");
    }

    private async Task<Guid> IdentificarAnaliseAsync(Guid bancaId)
    {
        ConfiguracaoVigenteDoProcesso leitor = new(ProcessoSeletivoRepositoryDeTeste.Criar(Contexto), ExemploDeProcessoSeletivo.Registro);
        Result<ConfiguracaoVigente> vigente = await leitor.LerDaVersaoAsync(ProcessoId, VersaoId, default);
        if (vigente.IsFailure)
        {
            throw new InvalidOperationException("Não foi possível ler a configuração da análise.");
        }

        AnaliseDoProcesso[] encontradas = [.. AcessoAsPortarias.DaConfiguracao(vigente.Value!.Configuracao).Where(a => a.TemABanca(bancaId))];
        if (encontradas.Length != 1)
        {
            throw new InvalidOperationException("A banca deve pertencer a uma única análise.");
        }

        return encontradas[0].AnaliseId;
    }

    private DesignacaoNaBanca CriarDesignacao(PessoaDaBanca pessoa, FuncaoNaBanca funcao, int diasDeVigencia)
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(Banca.BancaId, pessoa, TitularidadeNaBanca.Titular, funcao, Inicio, Inicio.AddDays(diasDeVigencia));
        designacao.Designar(PortariaId, VersaoId, Presidente, Inicio.AddDays(-1));
        return designacao;
    }

    internal async Task<VinculosDaBanca> BancaDeRecursoAsync()
    {
        FaseCronograma fase = await FaseDaBancaAsync(TipoDeBanca.AnaliseDeRecursos);
        return VinculosDaBanca.From(fase.Id, fase.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.AnaliseDeRecursos).Id)
            .ValorEsperado();
    }

    private async Task<FaseCronograma> FaseDaBancaAsync(TipoDeBanca tipo)
    {
        List<FaseCronograma> fases = await Contexto.Set<FaseCronograma>().Include(item => item.BancasRequeridas)
            .Where(item => item.ProcessoSeletivoId == ProcessoId).ToListAsync();
        return fases.Single(fase => fase.BancasRequeridas.Any(banca => banca.Tipo.Codigo == tipo));
    }

    internal async Task<VinculosDaBanca> BancaDaEtapaAsync(TipoDeBanca tipo = TipoDeBanca.Entrevista)
    {
        ProcessoSeletivo processo = await CenarioIdentidadeDasBancas.CarregarAsync(Contexto, ProcessoId);
        EtapaProcesso etapa = processo.Etapas.Single(e => e.Bancas.Any(b => b.Tipo.Codigo == tipo));
        VinculosDaBanca banca = VinculosDaBanca.From(Banca.FaseId, etapa.Bancas.Single(b => b.Tipo.Codigo == tipo).Id, etapa.Id).Value!;
        (await Contexto.Set<IdentidadeDaBanca>().AnyAsync(item => item.Id == banca.BancaId && item.ProcessoSeletivoId == ProcessoId)).Should().BeTrue();
        return banca;
    }

    internal async Task<VinculosDaBanca> DesignarNaEtapaAsync()
    {
        VinculosDaBanca banca = await BancaDaEtapaAsync();
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(banca.BancaId, new PessoaDaBanca(Presidente.Emissor, Presidente.ContaId),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Inicio, Inicio.AddDays(10));
        designacao.Designar(PortariaId, VersaoId, Presidente, Inicio.AddDays(-1));
        Contexto.Add(designacao);
        await Contexto.SaveChangesAsync();
        return banca;
    }

    internal async Task<DesignacaoNaBanca> IncluirEmMontagemAsync(VinculosDaBanca banca, PessoaDaBanca pessoa, FuncaoNaBanca funcao,
        TitularidadeNaBanca titularidade = TitularidadeNaBanca.Titular)
    {
        await IncluirNaPortariaAsync(pessoa, banca.BancaId);
        DesignacaoNaBanca linha = DesignacaoNaBanca.Criar(banca.BancaId, pessoa, titularidade, funcao, Inicio, null);
        linha.EscolhidaNaPortaria(PortariaId);
        Contexto.Add(linha);
        await Contexto.SaveChangesAsync();
        return linha;
    }

    internal async Task<DesignacaoNaBanca> DesignarAsync(VinculosDaBanca banca, PessoaDaBanca pessoa, FuncaoNaBanca funcao,
        TitularidadeNaBanca titularidade = TitularidadeNaBanca.Titular)
    {
        DesignacaoNaBanca linha = await IncluirEmMontagemAsync(banca, pessoa, funcao, titularidade);
        linha.Designar(PortariaId, VersaoId, Presidente, Inicio.AddDays(-1));
        await Contexto.SaveChangesAsync();
        return linha;
    }

    /// <summary>Grava a inscrição, já enviada, da pessoa neste processo.</summary>
    internal async Task InscreverAsync(PessoaDaBanca pessoa)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(ProcessoId, DateTimeOffset.UtcNow);
        inscricao.ContaId = pessoa.ContaId;
        inscricao.EmissorToken = pessoa.Emissor;
        Contexto.Add(inscricao);
        await Contexto.SaveChangesAsync();
    }

    internal Task<bool> TemDesignacaoNaBancaAsync(VinculosDaBanca banca, PessoaDaBanca pessoa, DateTimeOffset instante) =>
        Consulta.TemDesignacaoVigenteAsync(pessoa.Emissor, pessoa.ContaId, ProcessoId, banca, instante, CancellationToken.None);

    internal async Task<DesignacaoNaBanca[]> DesignacoesDaBancaAsync(Guid bancaId)
    {
        Contexto.ChangeTracker.Clear();
        return await Contexto.Set<DesignacaoNaBanca>().Where(d => d.BancaId == bancaId).OrderBy(d => d.Id).ToArrayAsync();
    }

    internal async Task<SubstituicaoNaBanca?> SubstituicaoAsync(Guid id)
    {
        Contexto.ChangeTracker.Clear();
        return await Contexto.Set<SubstituicaoNaBanca>().SingleOrDefaultAsync(s => s.Id == id);
    }

    internal async Task<int> SubstituicoesDaBancaAsync(Guid bancaId)
    {
        Contexto.ChangeTracker.Clear();
        return await Contexto.Set<SubstituicaoNaBanca>().CountAsync(s => s.BancaId == bancaId);
    }

    internal async Task SubstituirAsync(DateTimeOffset instanteDoRegistro, bool periodoVazio = false, PeriodoDaSubstituicao? periodo = null)
    {
        SubstituicaoNaBanca substituicao = SubstituicaoNaBanca.Criar(Banca.BancaId, Presidencia.Id, VicePresidencia.Id,
            periodo ?? PeriodoDaSubstituicao.Criar(Inicio.AddDays(2), Inicio.AddDays(4)),
            Presidente, TextoSensivelCifrado.Reidratar([1, 2, 3]), instanteDoRegistro);
        Contexto.Add(substituicao);
        await Contexto.SaveChangesAsync();
        if (periodoVazio)
        {
            substituicao.AnteciparFim(Inicio.AddDays(2));
            await Contexto.SaveChangesAsync();
        }
    }

    internal async Task<SubstituicaoNaBanca> SubstituirAsync(DesignacaoNaBanca substituida, DesignacaoNaBanca substituta,
        PeriodoDaSubstituicao? periodo = null)
    {
        SubstituicaoNaBanca substituicao = SubstituicaoNaBanca.Criar(substituida.BancaId, substituida.Id, substituta.Id,
            periodo ?? PeriodoDaSubstituicao.Criar(Inicio.AddDays(2), Inicio.AddDays(4)),
            Presidente, TextoSensivelCifrado.Reidratar([1, 2, 3]), Inicio);
        Contexto.Add(substituicao);
        await Contexto.SaveChangesAsync();
        return substituicao;
    }

    internal Task<bool> TemDesignacaoAsync(PessoaDaBanca pessoa, DateTimeOffset instante) =>
        Consulta.TemDesignacaoVigenteAsync(pessoa.Emissor, pessoa.ContaId, ProcessoId, Banca, instante, CancellationToken.None);

    public ValueTask DisposeAsync() => Contexto.DisposeAsync();
}
