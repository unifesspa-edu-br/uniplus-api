namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class SituacaoDosPeriodosNaComposicaoEndpointTests(CascadingFixture fixture)
{
    private static readonly DateTimeOffset Inicio = ApoioDoCadastroDasBancas.Manha;

    [Fact]
    public async Task Consultar_EtapaSemPeriodo_InformaAusencia()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync();
        VinculosDaBanca banca = await cenario.BancaDaEtapaAsync();
        JsonElement situacao = await ConsultarAsync(cenario, banca);
        situacao.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("SEM_PERIODO_INFORMADO");
        situacao.GetProperty("periodosComFaltas").EnumerateArray().Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_EtapaCompleta_InformaComposicaoCompleta()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync();
        VinculosDaBanca banca = await cenario.BancaDaEtapaAsync();
        await CadastrarPeriodoAsync(cenario, banca.BancaId);
        await DesignarPresidenciaAsync(cenario, banca.BancaId, Inicio.AddHours(2));
        JsonElement situacao = await ConsultarAsync(cenario, banca);
        situacao.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("COMPLETA");
        situacao.GetProperty("periodosComFaltas").EnumerateArray().Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_DesignacaoTerminaAntesDoPeriodo_InformaTrechoComFalta()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync();
        VinculosDaBanca banca = await cenario.BancaDaEtapaAsync();
        await CadastrarPeriodoAsync(cenario, banca.BancaId);
        await DesignarPresidenciaAsync(cenario, banca.BancaId, Inicio.AddHours(1));
        JsonElement situacao = await ConsultarAsync(cenario, banca);
        ConferirFalta(situacao, Inicio.AddHours(1), 1, true);
    }

    [Fact]
    public async Task Consultar_BancaCadastradaSemPessoas_InformaFalta()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync();
        VinculosDaBanca origem = await cenario.BancaDaEtapaAsync();
        Guid id = await ApoioDoCadastroDasBancas.CadastrarAoLadoAsync(cenario.Contexto, origem.BancaId, ApoioDoCadastroDasBancas.Periodo(1, 0, 2));
        VinculosDaBanca banca = VinculosDaBanca.From(origem.FaseId, id, origem.EtapaId).Value!;
        ConferirFalta(await ConsultarAsync(cenario, banca), Inicio, 1, true);
    }

    [Fact]
    public async Task Consultar_FaseSemEtapa_InformaSituacao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync();
        JsonElement situacao = await ConsultarAsync(cenario, cenario.Banca);
        situacao.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("SEM_PERIODO_INFORMADO");
    }

    private static void ConferirFalta(JsonElement situacao, DateTimeOffset inicio, int titulares, bool presidencia)
    {
        situacao.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("COM_FALTAS");
        JsonElement periodo = situacao.GetProperty("periodosComFaltas").EnumerateArray().Should().ContainSingle().Which;
        periodo.GetProperty("numeroDaChamada").GetInt32().Should().Be(1);
        periodo.GetProperty("iniciaEm").GetDateTimeOffset().Should().Be(Inicio);
        periodo.GetProperty("terminaEm").GetDateTimeOffset().Should().Be(Inicio.AddHours(2));
        JsonElement trecho = periodo.GetProperty("faltas").EnumerateArray().Should().ContainSingle().Which;
        trecho.GetProperty("iniciaEm").GetDateTimeOffset().Should().Be(inicio);
        trecho.GetProperty("terminaEm").GetDateTimeOffset().Should().Be(Inicio.AddHours(2));
        trecho.GetProperty("titulares").GetInt32().Should().Be(titulares);
        trecho.GetProperty("presidencia").GetBoolean().Should().Be(presidencia);
    }

    private static async Task CadastrarPeriodoAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid banca)
    {
        IdentidadeDaBanca identidade = await cenario.Contexto.Set<IdentidadeDaBanca>().SingleAsync(item => item.Id == banca);
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(identidade);
        cadastro.Alterar(new DadosDoCadastroDaBanca("Banca", null, [ApoioDoCadastroDasBancas.Periodo(1, 0, 2)])
        { FaseOrganizadaEmChamadas = true }, ApoioDoCadastroDasBancas.Autora, ApoioDoCadastroDasBancas.Instante).IsSuccess.Should().BeTrue();
        new CadastroDaBancaRepository(cenario.Contexto).Adicionar(cadastro);
        await cenario.Contexto.SaveChangesAsync();
    }

    private static async Task DesignarPresidenciaAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid banca, DateTimeOffset fim)
    {
        PessoaDaBanca pessoa = new("emissor", Guid.NewGuid().ToString(), "Pessoa de Teste");
        await cenario.IncluirNaPortariaAsync(pessoa, banca);
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(banca, pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia, Inicio, fim);
        designacao.Designar(cenario.PortariaId, cenario.VersaoId, pessoa, Inicio.AddDays(-1));
        cenario.Contexto.Add(designacao);
        await cenario.Contexto.SaveChangesAsync();
    }

    private Task<CenarioDeDesignacaoParaAutorizacao> CriarAsync() => CenarioDeDesignacaoParaAutorizacao.CriarAsync(
        () => CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString), 3650);

    private async Task<JsonElement> ConsultarAsync(CenarioDeDesignacaoParaAutorizacao cenario, VinculosDaBanca banca)
    {
        string conta = await ConcederAsync();
        string etapa = banca.EtapaId is Guid id ? $"/etapas/{id}" : string.Empty;
        string rota = $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{banca.FaseId}{etapa}/bancas/{banca.BancaId}/composicao";
        using HttpClient cliente = fixture.Factory.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        cliente.DefaultRequestHeaders.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri(rota, UriKind.Relative));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        JsonElement situacao = JsonSerializer.Deserialize<JsonElement>(corpo).GetProperty("situacaoDosPeriodos");
        situacao.GetRawText().Should().NotContain("Pessoa de Teste");
        situacao.GetRawText().Should().NotContain("\"nome\"");
        return situacao;
    }

    private async Task<string> ConcederAsync()
    {
        string conta = Guid.NewGuid().ToString();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.BancasConsultar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        return conta;
    }
}
