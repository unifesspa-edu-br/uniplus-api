namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeDesignacaoParaAutorizacao;

/// <summary>
/// A retificação já gravada, e ainda não vigente, muda as tabelas da configuração em edição, mas o ato continua sendo regido
/// pela versão que vigora: o lugar da banca vale na versão que os vínculos apontam, e só sem versão vale nas tabelas.
/// A versão 1 declara a banca de entrevista e a de heteroidentificação na etapa; a versão 2, que passa a vigorar em
/// <c>T</c>, retira a entrevista, e as tabelas já refletem a versão 2.
/// </summary>
public sealed class ConsultaDasDesignacoesNaBancaPorVersaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly PessoaDaBanca PresidenteDaEntrevista = new("emissor", "presidente-da-entrevista");
    private static readonly PessoaDaBanca PresidenteDaHeteroidentificacao = new("emissor", "presidente-da-heteroidentificacao");
    private static readonly DateTimeOffset InstanteDaDesignacao = Inicio.AddDays(1);
    private const int NumeroDaVersaoQueRetiraAEntrevista = 2;

    private sealed record Retificado(
        VinculosDaBanca Entrevista, VinculosDaBanca Heteroidentificacao, DateTimeOffset VigenteAPartirDe, Guid VersaoDoProcesso);

    [Fact(DisplayName = "antes de T, a presidência da banca retirada pela retificação vale na versão 1, que vigora")]
    public async Task AntesDeT_PresidenciaDaBancaRetirada_ValeNaVersaoQueVigora()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture.CreateDbContext, comSegundaBancaDeEtapa: true);
        Retificado retificado = await RetificarRetirandoAEntrevistaAsync(cenario);
        VinculosDaBanca naVersaoVigente = await ComAVersaoVigenteAsync(cenario, retificado.Entrevista, retificado.VigenteAPartirDe.AddTicks(-1));

        (await ExercePresidenciaAsync(cenario, PresidenteDaEntrevista, naVersaoVigente)).Should().BeTrue();
        (await cenario.TemDesignacaoNaBancaAsync(naVersaoVigente, PresidenteDaEntrevista, InstanteDaDesignacao)).Should().BeTrue();
    }

    [Fact(DisplayName = "sem versão nos vínculos, o lugar da banca vem das tabelas da configuração em edição, que já refletem a versão 2")]
    public async Task SemVersao_PertencimentoVemDasTabelas()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture.CreateDbContext, comSegundaBancaDeEtapa: true);
        Retificado retificado = await RetificarRetirandoAEntrevistaAsync(cenario);

        (await ExercePresidenciaAsync(cenario, PresidenteDaEntrevista, retificado.Entrevista)).Should().BeFalse();
        (await ExercePresidenciaAsync(cenario, PresidenteDaHeteroidentificacao, retificado.Heteroidentificacao)).Should().BeTrue();
    }

    [Fact(DisplayName = "a partir de T, a presidência da banca retirada é recusada e a da banca que a versão 2 declara passa")]
    public async Task ApartirDeT_PresidenciaDaBancaRetiradaRecusada_EADaBancaDaVersaoNovaPassa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture.CreateDbContext, comSegundaBancaDeEtapa: true);
        Retificado retificado = await RetificarRetirandoAEntrevistaAsync(cenario);
        VinculosDaBanca entrevista = await ComAVersaoVigenteAsync(cenario, retificado.Entrevista, retificado.VigenteAPartirDe);
        VinculosDaBanca heteroidentificacao = await ComAVersaoVigenteAsync(cenario, retificado.Heteroidentificacao, retificado.VigenteAPartirDe);

        entrevista.VersaoConfiguracaoId.Should().Be(retificado.VersaoDoProcesso);
        (await ExercePresidenciaAsync(cenario, PresidenteDaEntrevista, entrevista)).Should().BeFalse();
        (await ExercePresidenciaAsync(cenario, PresidenteDaHeteroidentificacao, heteroidentificacao)).Should().BeTrue();
    }

    [Fact(DisplayName = "a versão de outro processo não confirma o lugar da banca")]
    public async Task VersaoDeOutroProcesso_NaoConfirmaOLugar()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture.CreateDbContext, comSegundaBancaDeEtapa: true);
        await using CenarioDeDesignacaoParaAutorizacao outro = await CriarAsync(fixture.CreateDbContext);
        VinculosDaBanca entrevista = (await RetificarRetirandoAEntrevistaAsync(cenario)).Entrevista;
        VinculosDaBanca daVersaoDeOutro = VinculosDaBanca.From(entrevista.FaseId, entrevista.BancaId, entrevista.EtapaId, outro.VersaoId).Value!;

        (await ExercePresidenciaAsync(cenario, PresidenteDaEntrevista, daVersaoDeOutro)).Should().BeFalse();
    }

    private static Task<bool> ExercePresidenciaAsync(CenarioDeDesignacaoParaAutorizacao cenario, PessoaDaBanca pessoa, VinculosDaBanca banca) =>
        cenario.Consulta.ExercePresidenciaAsync(pessoa.Emissor, pessoa.ContaId, cenario.ProcessoId, banca, InstanteDaDesignacao, default);

    private async Task<VinculosDaBanca> ComAVersaoVigenteAsync(CenarioDeDesignacaoParaAutorizacao cenario, VinculosDaBanca banca, DateTimeOffset instante)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ConfiguracaoVigenteDoProcesso vigentes = new(ProcessoSeletivoRepositoryDeTeste.Criar(db), ExemploDeProcessoSeletivo.Registro);
        ConfiguracaoVigente vigente = (await vigentes.LerAsync(cenario.ProcessoId, instante, CancellationToken.None)).Value!;

        return VinculosDaBanca.From(banca.FaseId, banca.BancaId, banca.EtapaId, vigente.VersaoConfiguracaoId).Value!;
    }

    private async Task<Retificado> RetificarRetirandoAEntrevistaAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        VinculosDaBanca entrevista = await cenario.BancaDaEtapaAsync();
        VinculosDaBanca heteroidentificacao = await cenario.BancaDaEtapaAsync(TipoDeBanca.Heteroidentificacao);
        await cenario.DesignarAsync(entrevista, PresidenteDaEntrevista, FuncaoNaBanca.Presidencia);
        await cenario.DesignarAsync(heteroidentificacao, PresidenteDaHeteroidentificacao, FuncaoNaBanca.Presidencia);
        (Guid versao, DateTimeOffset vigenteAPartirDe) = await GravarRetificacaoSemAEntrevistaAsync(cenario.ProcessoId);
        cenario.Contexto.ChangeTracker.Clear();
        return new Retificado(entrevista, heteroidentificacao, vigenteAPartirDe, versao);
    }

    /// <summary>
    /// O banco guarda o instante em microssegundos e descarta o resto. Sem esse arredondamento, o instante um tick antes da
    /// vigência calculada em memória cairia, depois de gravado, sobre ela ou depois dela, e a versão nova já vigoraria.
    /// </summary>
    private static DateTimeOffset ComPrecisaoDoBanco(DateTimeOffset instante) =>
        instante.AddTicks(-(instante.Ticks % TimeSpan.TicksPerMicrosecond));

    private async Task<(Guid VersaoId, DateTimeOffset VigenteAPartirDe)> GravarRetificacaoSemAEntrevistaAsync(Guid processoId)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ProcessoSeletivo processo = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterComConfiguracaoAsync(processoId, CancellationToken.None))!;
        EtapaProcesso etapa = processo.Etapas.Single();
        Guid entrevista = etapa.Bancas.Single(banca => banca.Tipo.Codigo == TipoDeBanca.Entrevista).Id;
        processo.IdentidadesDasBancas.Single(identidade => identidade.Id == entrevista).RetirarNaVersao(NumeroDaVersaoQueRetiraAEntrevista);
        etapa.DefinirBancas([etapa.Bancas.Single(banca => banca.Tipo.Codigo == TipoDeBanca.Heteroidentificacao)]);
        await db.SaveChangesAsync();
        DateTimeOffset vigenteAPartirDe = ComPrecisaoDoBanco(DateTimeOffset.UtcNow.AddYears(1));
        DadosEdital dados = DadosEdital.Criar("002/2026", Inicio, Inicio.AddDays(30), Guid.CreateVersion7()).Value!;

        VersaoConfiguracao versao = await PublicacaoDoProcessoDeTeste.GravarRetificacaoVigenteAPartirDeAsync(db, processoId, processo, dados, vigenteAPartirDe);
        return (versao.Id, versao.VigenteAPartirDe);
    }
}
