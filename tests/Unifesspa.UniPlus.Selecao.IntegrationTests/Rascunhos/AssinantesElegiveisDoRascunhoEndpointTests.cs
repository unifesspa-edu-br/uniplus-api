namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.HostComAssinantesDeTeste;

/// <summary>
/// A consulta de quem pode assinar uma fase do rascunho pela rota: registra quem consultou com a conta, o instante,
/// a permissão, a unidade dona e o processo, sem nenhuma pessoa da lista; sem registro, nada é entregue; as recusas
/// não leem o cadastro.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class AssinantesElegiveisDoRascunhoEndpointTests(CascadingFixture fixture)
{
    private const string ContaConsulta = "conta-ficticia-consulta";

    [Theory]
    [InlineData("", "uniplus.selecao.processo_seletivo.fase_sem_unidade_responsavel")]
    [InlineData(",\"unidadeResponsavelCodigo\":\"NAO-EXISTE\"", "uniplus.selecao.fase_cronograma.unidade_responsavel_nao_encontrada")]
    public async Task Listar_UnidadeAusenteOuDesconhecida_RetornaCodigoCorrespondente(string unidade, string codigo)
    {
        const string conta = "conta-ficticia-consulta";
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComTipoDeFase();
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await cliente.ConcederAsync(conta, UnidadesDeTeste.Ceps.OrigemId);
        string documento = "{\"formato\":\"uniplus.selecao.configuracao\",\"versaoFormato\":1,\"identificacao\":{\"nome\":\"Processo fictício\",\"unidadeAdministradoraCodigo\":\"CEPS\"},\"cronograma\":{\"fases\":[{\"chave\":\"fase\",\"tipoFaseCodigo\":\"INSCRICAO\"" + unidade + "}]}}";
        Guid id = await cliente.CriarComDocumentoAsync(conta, documento);
        int antes = RegistrosDoProcesso(host, id).Count;
        using HttpResponseMessage resposta = await cliente.EnviarAsync(conta, HttpMethod.Get, $"{ClienteDoRascunhoDeTeste.Rota}/{id}/fases/fase/assinantes-elegiveis");
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableContent);
        JsonElement corpo = await ClienteDoRascunhoDeTeste.Corpo(resposta);
        corpo.ToString().Should().Contain(codigo);
        RegistrosDoProcesso(host, id).Count.Should().Be(antes);
    }

    [Fact(DisplayName = "A consulta permitida entrega os nomes e registra quem consultou, sem nenhuma pessoa da lista no registro")]
    public async Task Listar_ConsultaPermitida_RegistraQuemConsultouSemOsNomesDaLista()
    {
        IAssinanteReader assinantes = CadastroComDuasPessoas();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostCom(assinantes);
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await cliente.ConcederAsync(ContaConsulta, UnidadesDeTeste.Ceps.OrigemId);
        Guid id = await cliente.CriarComDocumentoAsync(ContaConsulta, DocumentoDaFase());
        using HttpResponseMessage resposta = await cliente.EnviarAsync(ContaConsulta, HttpMethod.Get, RotaDaConsulta(id, "fase"));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        NomesDaLista(await ClienteDoRascunhoDeTeste.Corpo(resposta)).Should().Equal((PessoaA, "CEPS"), (PessoaB, "CEPS"));
        ExigirRegistroDaConsulta(host, id, ContaConsulta);
    }

    [Fact(DisplayName = "A lista vazia também gera o registro")]
    public async Task Listar_ListaVazia_GeraRegistro()
    {
        IAssinanteReader assinantes = CadastroSemPessoas();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostCom(assinantes);
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await cliente.ConcederAsync(ContaConsulta, UnidadesDeTeste.Ceps.OrigemId);
        Guid id = await cliente.CriarComDocumentoAsync(ContaConsulta, DocumentoDaFase());
        using HttpResponseMessage resposta = await cliente.EnviarAsync(ContaConsulta, HttpMethod.Get, RotaDaConsulta(id, "fase"));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        NomesDaLista(await ClienteDoRascunhoDeTeste.Corpo(resposta)).Should().BeEmpty();
        RegistroDoProcesso(host, id).Permitido.Should().BeTrue();
    }

    [Fact(DisplayName = "Repetir a consulta gera um registro novo por consulta")]
    public async Task Listar_ConsultaRepetida_GeraUmRegistroPorConsulta()
    {
        IAssinanteReader assinantes = CadastroSemPessoas();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostCom(assinantes);
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await cliente.ConcederAsync(ContaConsulta, UnidadesDeTeste.Ceps.OrigemId);
        Guid id = await cliente.CriarComDocumentoAsync(ContaConsulta, DocumentoDaFase());
        await cliente.EnviarAsync(ContaConsulta, HttpMethod.Get, RotaDaConsulta(id, "fase"));
        await cliente.EnviarAsync(ContaConsulta, HttpMethod.Get, RotaDaConsulta(id, "fase"));
        RegistrosDoProcesso(host, id).Should().HaveCount(2);
    }

    [Fact(DisplayName = "Quando o registro não pode ser gravado, a resposta é 503 sem nenhum nome e o cadastro não é lido")]
    public async Task Listar_RegistroDeAcessoFalha_IndisponivelSemNomesESemLeituraDoCadastro()
    {
        IAssinanteReader assinantes = CadastroComDuasPessoas();
        Guid id = await CriarRascunhoAsync(assinantes);
        await using WebApplicationFactory<HostAssemblyMarker> comFalha = HostCom(assinantes, registroQueFalha: true);
        ClienteDoRascunhoDeTeste clienteFalha = new(fixture) { HostComGeoSubstituido = comFalha };
        await ExigirIndisponivelSemNomesAsync(clienteFalha, id, assinantes);
    }

    [Fact(DisplayName = "Sem permissão, a resposta continua a mesma, o cadastro não é lido e a negativa fica registrada")]
    public async Task Listar_SemPermissao_MantemRecusaAtualSemLerOCadastroENegativaRegistrada()
    {
        const string semPermissao = "conta-ficticia-sem-permissao";
        IAssinanteReader assinantes = CadastroComDuasPessoas();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostCom(assinantes);
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await cliente.ConcederAsync(ContaConsulta, UnidadesDeTeste.Ceps.OrigemId);
        Guid id = await cliente.CriarComDocumentoAsync(ContaConsulta, DocumentoDaFase());
        using HttpResponseMessage resposta = await cliente.EnviarAsync(semPermissao, HttpMethod.Get, RotaDaConsulta(id, "fase"));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
        corpo.Should().NotContain(PessoaA).And.NotContain(PessoaB).And.NotContain(ContaA).And.NotContain(ContaB);
        await assinantes.DidNotReceiveWithAnyArgs().ListarAptosDasUnidadesAsync(default!, default);
        host.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Any(r => r.AtorContaId == semPermissao && r.ProcessoId == id && r.Resultado == ResultadoDoAcesso.Negado).Should().BeTrue();
    }

    [Fact(DisplayName = "Fase inexistente mantém a recusa atual e não lê o cadastro")]
    public async Task Listar_FaseInexistente_MantemRecusaAtualSemLerOCadastro()
    {
        IAssinanteReader assinantes = CadastroComDuasPessoas();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostCom(assinantes);
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await cliente.ConcederAsync(ContaConsulta, UnidadesDeTeste.Ceps.OrigemId);
        Guid id = await cliente.CriarComDocumentoAsync(ContaConsulta, DocumentoDaFase());
        int antes = RegistrosDoProcesso(host, id).Count;
        using HttpResponseMessage resposta = await cliente.EnviarAsync(ContaConsulta, HttpMethod.Get, RotaDaConsulta(id, "outra"));
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ClienteDoRascunhoDeTeste.Corpo(resposta)).ToString()
            .Should().Contain("uniplus.selecao.motivo_de_decisao.fase_ou_etapa_nao_encontrada");
        await assinantes.DidNotReceiveWithAnyArgs().ListarAptosDasUnidadesAsync(default!, default);
        RegistrosDoProcesso(host, id).Count.Should().Be(antes);
    }

    private async Task<Guid> CriarRascunhoAsync(IAssinanteReader assinantes)
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = HostCom(assinantes);
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await cliente.ConcederAsync(ContaConsulta, UnidadesDeTeste.Ceps.OrigemId);
        return await cliente.CriarComDocumentoAsync(ContaConsulta, DocumentoDaFase());
    }

    private static async Task ExigirIndisponivelSemNomesAsync(ClienteDoRascunhoDeTeste clienteFalha, Guid id, IAssinanteReader assinantes)
    {
        using HttpResponseMessage resposta = await clienteFalha.EnviarAsync(ContaConsulta, HttpMethod.Get, RotaDaConsulta(id, "fase"));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, corpo);
        corpo.Should().Contain("uniplus.autorizacao.registro_de_acesso.falha_ao_gravar");
        corpo.Should().NotContain(PessoaA).And.NotContain(PessoaB).And.NotContain(ContaA).And.NotContain(ContaB);
        await assinantes.DidNotReceiveWithAnyArgs().ListarAptosDasUnidadesAsync(default!, default);
    }

    private static void ExigirRegistroDaConsulta(WebApplicationFactory<HostAssemblyMarker> host, Guid rascunho, string conta)
    {
        RegistroDecisaoAcesso registro = RegistroDoProcesso(host, rascunho);
        registro.AtorContaId.Should().Be(conta);
        registro.Instante.Should().NotBe(default);
        registro.Permissao.Should().Be(PermissaoSelecao.ProcessosConfigurar.Codigo);
        registro.UnidadeProprietariaId.Should().Be(UnidadesDeTeste.Ceps.OrigemId);
        registro.ProcessoId.Should().Be(rascunho);
        registro.ResourceId.Should().Be(rascunho);
        registro.ResourceTipo.Should().Be(ResourceTiposSelecao.ProcessoSeletivo);
        registro.Permitido.Should().BeTrue();
        JsonSerializer.Serialize(registro).Should().NotContain(PessoaA).And.NotContain(PessoaB).And.NotContain(ContaA).And.NotContain(ContaB);
    }

    private static string RotaDaConsulta(Guid id, string chave) => $"{ClienteDoRascunhoDeTeste.Rota}/{id}/fases/{chave}/assinantes-elegiveis";

    private static string DocumentoDaFase() =>
        """{"formato":"uniplus.selecao.configuracao","versaoFormato":1,"identificacao":{"nome":"Processo fictício","unidadeAdministradoraCodigo":"CEPS"},"cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"INSCRICAO","unidadeResponsavelCodigo":"CEPS"}]}}""";

    private static IAssinanteReader CadastroComDuasPessoas()
    {
        IAssinanteReader assinantes = Substitute.For<IAssinanteReader>();
        assinantes.ListarAptosDasUnidadesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new AssinanteView(ContaA, PessoaA, UnidadesDeTeste.Ceps.OrigemId, true, true),
                new AssinanteView(ContaB, PessoaB, UnidadesDeTeste.Ceps.OrigemId, true, true)]);
        assinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns([]);
        return assinantes;
    }

    private static IAssinanteReader CadastroSemPessoas()
    {
        IAssinanteReader assinantes = Substitute.For<IAssinanteReader>();
        assinantes.ListarAptosDasUnidadesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        assinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns([]);
        return assinantes;
    }

    private static (string? Nome, string? Sigla)[] NomesDaLista(JsonElement corpo) =>
        [.. corpo.EnumerateArray().Select(pessoa =>
            (pessoa.GetProperty("nome").GetString(), pessoa.GetProperty("unidade").GetProperty("sigla").GetString()))];

    private static RegistroDecisaoAcesso RegistroDoProcesso(WebApplicationFactory<HostAssemblyMarker> host, Guid rascunho) =>
        RegistrosDoProcesso(host, rascunho).Single();

    private static IReadOnlyList<RegistroDecisaoAcesso> RegistrosDoProcesso(WebApplicationFactory<HostAssemblyMarker> host, Guid rascunho) =>
        [.. host.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(r => r.ProcessoId == rascunho && r.Permissao == PermissaoSelecao.ProcessosConfigurar.Codigo && r.ResourceId is not null)];

    private WebApplicationFactory<HostAssemblyMarker> HostCom(IAssinanteReader assinantes, bool registroQueFalha = false)
    {
        ITipoFaseReader tipos = Substitute.For<ITipoFaseReader>();
        tipos.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);
        return fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(tipos));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(assinantes));
            if (registroQueFalha) services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, AcessoAFaseDoProcessoEndpointTests.RegistroQueFalha>());
        }));
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComTipoDeFase()
    {
        ITipoFaseReader tipos = Substitute.For<ITipoFaseReader>();
        tipos.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);
        return fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(tipos))));
    }
}
