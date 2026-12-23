namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeDesignacaoParaAutorizacao;

/// <summary>
/// As bancas em que a pessoa julga recurso, respondidas pela consulta de capacidades com a permissão efetiva, a designação, a
/// substituição e o impedimento gravados no banco.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class AcessoDaBancaDeRecursoEndpointTests(CascadingFixture fixture)
{
    private static readonly DateTimeOffset FimDaVigencia = Inicio.AddDays(3650);

    private static string NovaConta() => $"recurso.{Guid.NewGuid():N}";

    private static PessoaDaBanca Pessoa(string conta) => new(TestAuthHandler.DefaultIssuer, conta);

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }

    private Task<CenarioDeDesignacaoParaAutorizacao> CenarioAsync() => CenarioDeDesignacaoParaAutorizacao.CriarAsync(CriarContexto, 3650);

    private static async Task<VinculosDaBanca> BancaDeRecursoAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        FaseCronograma fase = await cenario.Contexto.Set<FaseCronograma>().Include(item => item.BancasRequeridas)
            .SingleAsync(item => item.ProcessoSeletivoId == cenario.ProcessoId);
        return VinculosDaBanca.From(fase.Id, fase.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.AnaliseDeRecursos).Id).Value!;
    }

    private async Task<string> ContaComPermissoesAsync(Guid unidadeId)
    {
        string conta = NovaConta();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services,
            PermissaoSelecao.RecursosJulgar.Codigo, PermissaoSelecao.RecursosPresidirJulgamento.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(unidadeId));
        return conta;
    }

    private Task<string> ContaNaUnidadeDaFaseAsync() => ContaComPermissoesAsync(UnidadesDeTeste.Ceps.OrigemId);

    private async Task<IReadOnlyList<(Guid BancaId, bool PodePresidir)>> BancasDeRecursoAsync(string conta, Guid processoId)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri($"/api/selecao/processos-seletivos/{processoId}/capacidades-na-banca", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        return [.. json.RootElement.GetProperty("bancasDeRecurso").EnumerateArray()
            .Select(static banca => (banca.GetProperty("bancaId").GetGuid(), banca.GetProperty("podePresidir").GetBoolean()))];
    }

    [Theory(DisplayName = "o titular designado julga, e só a presidência preside")]
    [InlineData(FuncaoNaBanca.Integrante, false)]
    [InlineData(FuncaoNaBanca.VicePresidencia, false)]
    [InlineData(FuncaoNaBanca.Presidencia, true)]
    public async Task Titular_Julga(FuncaoNaBanca funcao, bool preside)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await BancaDeRecursoAsync(cenario);
        string conta = await ContaNaUnidadeDaFaseAsync();
        await cenario.DesignarAsync(banca, Pessoa(conta), funcao);

        (await BancasDeRecursoAsync(conta, cenario.ProcessoId)).Should().Equal((banca.BancaId, preside));
    }

    [Fact(DisplayName = "na substituição, o vice preside e a presidência substituída deixa de julgar")]
    public async Task ViceEmSubstituicao_Preside()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await BancaDeRecursoAsync(cenario);
        string presidencia = await ContaNaUnidadeDaFaseAsync();
        string vice = await ContaNaUnidadeDaFaseAsync();
        await cenario.SubstituirAsync(
            await cenario.DesignarAsync(banca, Pessoa(presidencia), FuncaoNaBanca.Presidencia),
            await cenario.DesignarAsync(banca, Pessoa(vice), FuncaoNaBanca.VicePresidencia),
            PeriodoDaSubstituicao.Criar(Inicio, FimDaVigencia));

        (await BancasDeRecursoAsync(vice, cenario.ProcessoId)).Should().Equal((banca.BancaId, true));
        (await BancasDeRecursoAsync(presidencia, cenario.ProcessoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "o suplente só julga enquanto substitui um titular")]
    public async Task Suplente_SoJulgaSubstituindo()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await BancaDeRecursoAsync(cenario);
        string conta = await ContaNaUnidadeDaFaseAsync();
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(banca, Pessoa(conta), FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        (await BancasDeRecursoAsync(conta, cenario.ProcessoId)).Should().BeEmpty();

        DesignacaoNaBanca titular = await cenario.DesignarAsync(banca, Pessoa(NovaConta()), FuncaoNaBanca.Integrante);
        await cenario.SubstituirAsync(titular, suplente, PeriodoDaSubstituicao.Criar(Inicio, FimDaVigencia));

        (await BancasDeRecursoAsync(conta, cenario.ProcessoId)).Should().Equal((banca.BancaId, false));
    }

    [Fact(DisplayName = "quem está inscrito no processo não julga, mesmo designado")]
    public async Task Inscrita_NaoJulga()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        string conta = await ContaNaUnidadeDaFaseAsync();
        await cenario.DesignarAsync(await BancaDeRecursoAsync(cenario), Pessoa(conta), FuncaoNaBanca.Presidencia);
        await InscreverAsync(cenario, conta);

        (await BancasDeRecursoAsync(conta, cenario.ProcessoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "quem está designado só em outra banca não julga recurso")]
    public async Task DesignadaEmOutraBanca_NaoJulga()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        string conta = await ContaNaUnidadeDaFaseAsync();
        await cenario.DesignarAsync(await cenario.BancaDaEtapaAsync(), Pessoa(conta), FuncaoNaBanca.Integrante);

        (await BancasDeRecursoAsync(conta, cenario.ProcessoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "a banca que não julga recurso não aparece, mesmo com a pessoa designada a ela")]
    public async Task BancaQueNaoJulgaRecurso_NaoAparece()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await BancaDeRecursoAsync(cenario);
        string conta = await ContaNaUnidadeDaFaseAsync();
        await cenario.DesignarAsync(cenario.Banca, Pessoa(conta), FuncaoNaBanca.Integrante);
        await cenario.DesignarAsync(banca, Pessoa(conta), FuncaoNaBanca.Integrante);

        (await BancasDeRecursoAsync(conta, cenario.ProcessoId)).Should().Equal((banca.BancaId, false));
    }

    [Fact(DisplayName = "a banca que a configuração vigente não indica aparece enquanto tem recurso pendente, só para quem foi designado a ela, e some depois da decisão")]
    public async Task BancaComRecursoPendente_ApareceAteADecisao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        (string designada, string semDesignacao) = (await ContaNaUnidadeDaFaseAsync(), await ContaNaUnidadeDaFaseAsync());
        await cenario.DesignarAsync(cenario.Banca, Pessoa(designada), FuncaoNaBanca.Integrante);
        (await BancasDeRecursoAsync(designada, cenario.ProcessoId)).Should().BeEmpty();

        JulgamentoDeRecurso julgamento = await RecursoEncaminhadoNoBanco.GravarAsync(cenario, cenario.Banca.BancaId);
        (await BancasDeRecursoAsync(designada, cenario.ProcessoId)).Should().Equal((cenario.Banca.BancaId, false));
        (await BancasDeRecursoAsync(semDesignacao, cenario.ProcessoId)).Should().BeEmpty();

        await RecursoEncaminhadoNoBanco.DecidirAsync(cenario.Contexto, julgamento);
        (await BancasDeRecursoAsync(designada, cenario.ProcessoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "a permissão concedida em outra unidade não alcança a banca")]
    public async Task PermissaoEmOutraUnidade_NaoJulga()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        string conta = await ContaComPermissoesAsync(UnidadesDeTeste.Cga.OrigemId);
        await cenario.DesignarAsync(await BancaDeRecursoAsync(cenario), Pessoa(conta), FuncaoNaBanca.Presidencia);

        (await BancasDeRecursoAsync(conta, cenario.ProcessoId)).Should().BeEmpty();
    }

    private static async Task InscreverAsync(CenarioDeDesignacaoParaAutorizacao cenario, string conta)
    {
        cenario.Contexto.Set<InscricaoRecord>().Add(InscricaoEnviada(cenario, conta, Guid.NewGuid()));
        await cenario.Contexto.SaveChangesAsync();
    }

    private static InscricaoRecord InscricaoEnviada(CenarioDeDesignacaoParaAutorizacao cenario, string conta, Guid id) => new()
    {
        Id = id,
        ProcessoSeletivoId = cenario.ProcessoId,
        VersaoFormularioId = cenario.VersaoId,
        CpfIndice = Guid.NewGuid().ToByteArray(),
        ContaId = conta,
        EmissorToken = TestAuthHandler.DefaultIssuer,
        Situacao = SituacaoInscricao.Enviada,
        NumeroInscricao = id.ToString("N")[..20],
        Revisao = 1,
        CreatedAt = DateTimeOffset.UtcNow,
    };
}
