namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.DadosCandidato;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Contrato HTTP da manutenção do catálogo de dados pela permissão de manter
/// (UNI-REQ-0143, ADR-0136): valores de domínio, derivado, agregado e alteração da definição.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class DadoCandidatoAdminDefinicaoEndpointTests(ConfiguracaoEndpointFixture fixture) : DadoCandidatoAdminEndpointTestBase(fixture)
{
    [Fact(DisplayName = "Valor de domínio é acrescentado e desativado, nunca removido; desativar de novo é recusado")]
    public async Task ValoresDeDominio()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await CadastrarAsync(client, DadoCategorico());
        await AcrescentarValorAsync(client, id, "EJA", "Educação de jovens e adultos", 0);
        await ConferirAsync(client, HttpMethod.Delete, $"{Base}/{id}/valores/EJA", corpo: null, HttpStatusCode.NoContent);
        await ConferirAsync(client, HttpMethod.Delete, $"{Base}/{id}/valores/EJA", corpo: null, HttpStatusCode.UnprocessableEntity);

        using JsonDocument dado = await ObterAsync(client, id);
        JsonElement valor = Em(dado, "definicao", "valores", "declarados").EnumerateArray().Single();
        valor.GetProperty("codigo").GetString().Should().Be("EJA");
        valor.GetProperty("ativo").GetBoolean().Should().BeFalse();
    }

    [Fact(DisplayName = "Valor é corrigido e reordenado pelos PUTs; o código não muda")]
    public async Task CorrecaoEReordenacaoDosValores()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await CadastrarAsync(client, DadoCategorico());
        await AcrescentarValorAsync(client, id, "EJA", "EJA", 0);
        await AcrescentarValorAsync(client, id, "REGULAR", "Regular", 1);
        await ConferirAsync(client, HttpMethod.Put, $"{Base}/{id}/valores/EJA", new { descricao = "Educação de jovens e adultos", orientacao = "Cursou o supletivo." }, HttpStatusCode.NoContent);
        await ConferirAsync(client, HttpMethod.Put, $"{Base}/{id}/ordem-dos-valores", new { codigos = new[] { "REGULAR", "EJA" } }, HttpStatusCode.NoContent);

        using JsonDocument dado = await ObterAsync(client, id);
        JsonElement[] valores = [.. Em(dado, "definicao", "valores", "declarados").EnumerateArray().OrderBy(static v => v.GetProperty("ordem").GetInt32())];
        valores.Select(static v => v.GetProperty("codigo").GetString()).Should().Equal("REGULAR", "EJA");
        valores[1].GetProperty("descricao").GetString().Should().Be("Educação de jovens e adultos");
        valores[1].GetProperty("orientacao").GetString().Should().Be("Cursou o supletivo.");
    }

    [Fact(DisplayName = "A reordenação com lista incompleta ou ausente e a correção de valor inexistente são recusadas")]
    public async Task ReordenacaoECorrecaoInvalidas()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await CadastrarAsync(client, DadoCategorico());
        await AcrescentarValorAsync(client, id, "EJA", "EJA", 0);
        await AcrescentarValorAsync(client, id, "REGULAR", "Regular", 1);

        await ConferirAsync(client, HttpMethod.Put, $"{Base}/{id}/ordem-dos-valores", new { codigos = new[] { "REGULAR" } }, HttpStatusCode.UnprocessableEntity);
        await ConferirAsync(client, HttpMethod.Put, $"{Base}/{id}/ordem-dos-valores", new { codigos = (string[]?)null }, HttpStatusCode.UnprocessableEntity);
        await ConferirAsync(client, HttpMethod.Put, $"{Base}/{id}/valores/NAO_EXISTE", new { descricao = "Qualquer" }, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Derivado por regra é cadastrado, recebe regras padrão e as devolve como gravou")]
    public async Task DerivadoComRegrasPadrao()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        string dependencia = CodigoUnico();
        await CadastrarAsync(client, DadoBooleano(dependencia));
        Guid id = await CadastrarDerivadoComValorEjaAsync(client);
        object regras = new
        {
            regras = new[] { new { contribui = "EJA", quando = new[] { new[] { new { dado = dependencia, operador = "IGUAL", valor = true } } } } },
        };
        await ConferirAsync(client, HttpMethod.Put, $"{Base}/{id}/regras-padrao", regras, HttpStatusCode.NoContent);

        using JsonDocument dado = await ObterAsync(client, id);
        Em(dado, "definicao", "cardinalidade", "codigo").GetString().Should().Be("VARIOS_VALORES");
        ConferirRegraEja(dado, dependencia);
    }

    [Fact(DisplayName = "Regras padrão sem a lista, ou com condição sem valor, são recusadas com 422 e não viram erro interno")]
    public async Task RegrasPadraoInvalidas()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        string dependencia = CodigoUnico();
        await CadastrarAsync(client, DadoBooleano(dependencia));
        Guid id = await CadastrarDerivadoComValorEjaAsync(client);
        object semValor = new
        {
            regras = new[] { new { contribui = "EJA", quando = new[] { new[] { new { dado = dependencia, operador = "IGUAL" } } } } },
        };

        await ConferirAsync(client, HttpMethod.Put, $"{Base}/{id}/regras-padrao", new { }, HttpStatusCode.UnprocessableEntity, "corpo sem a lista não apaga as regras");
        await ConferirAsync(client, HttpMethod.Put, $"{Base}/{id}/regras-padrao", semValor, HttpStatusCode.UnprocessableEntity, "condição sem valor é recusada, não vira erro interno");
    }

    [Fact(DisplayName = "Agregado sobre dado de membro é cadastrado com o vínculo ao dado de membro")]
    public async Task AgregadoSobreDadoDeMembro()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        string membro = CodigoUnico();
        await CadastrarAsync(client, DadoBooleanoDeMembro(membro));

        Guid id = await CadastrarAsync(client, Agregado(membro), "/agregados");

        using JsonDocument dado = await ObterAsync(client, id);
        Em(dado, "definicao", "resolucao", "binding").GetString().Should().Be($"RESUMO_DE_GRUPO:{membro}");
    }

    [Fact(DisplayName = "Agregado sobre dado do candidato é recusado")]
    public async Task AgregadoSobreDadoDoCandidato_Retorna422()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        string doCandidato = CodigoUnico();
        await CadastrarAsync(client, DadoBooleano(doCandidato));

        await ConferirAsync(client, HttpMethod.Post, $"{Base}/agregados", Agregado(doCandidato), HttpStatusCode.UnprocessableEntity);
    }

    [Fact(DisplayName = "O contrato lido pela Seleção expõe no agregado categórico os valores do dado de membro")]
    public async Task AgregadoCategorico_ReaderExpoeOsValoresDoDadoDeMembro()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        string membro = CodigoUnico();
        Guid idDoMembro = await CadastrarAsync(client, DadoCategoricoDeMembro(membro));
        await AcrescentarValorAsync(client, idDoMembro, "RURAL", "Trabalho rural", 0);
        string agregado = CodigoUnico();
        await CadastrarAsync(client, Agregado(membro, agregado), "/agregados");

        await using AsyncServiceScope escopo = Fixture.Factory.Services.CreateAsyncScope();
        IDadoCandidatoReader reader = escopo.ServiceProvider.GetRequiredService<IDadoCandidatoReader>();
        (await reader.ListarAsync()).Single(v => v.Codigo == agregado).ValoresDominio.Should().Equal("RURAL");
        (await reader.ObterPorCodigoAsync(agregado))!.ValoresDominio.Should().Equal("RURAL");
    }

    [Fact(DisplayName = "A definição do dado declarado é alterada pelo PUT /definicao; código, origem e vínculo ficam")]
    public async Task AlterarDefinicao_DadoDeclarado_Retorna204()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        string codigo = CodigoUnico();
        Guid id = await CadastrarAsync(client, DadoBooleano(codigo));
        await ConferirAsync(client, HttpMethod.Put, $"{Base}/{id}/definicao", DefinicaoCategorica(), HttpStatusCode.NoContent);

        using JsonDocument dado = await ObterAsync(client, id);
        Em(dado, "definicao", "dominio", "codigo").GetString().Should().Be("OPCAO");
        Em(dado, "definicao", "valores", "fonte", "codigo").GetString().Should().Be("CATALOGO");
        Em(dado, "definicao", "resolucao", "pontoResolucao").GetString().Should().Be("INSCRICAO");
        Em(dado, "codigo").GetString().Should().Be(codigo);
        Em(dado, "definicao", "resolucao", "binding").GetString().Should().Be($"CAMPO_FORMULARIO:{codigo}");
    }

    [Fact(DisplayName = "Eixo recusado pela definição volta como 422 no campo do eixo, e o dado não muda")]
    public async Task AlterarDefinicao_EixoIncoerente_Retorna422NoCampo()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await CadastrarAsync(client, DadoBooleano(CodigoUnico()));

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{id}/definicao", DefinicaoBooleanaComFonteDeValores());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("errors").EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("field").GetString().Should().Be("fonteValores");
        using JsonDocument dado = await ObterAsync(client, id);
        Em(dado, "definicao", "dominio", "codigo").GetString().Should().Be("SIM_OU_NAO");
    }

    [Fact(DisplayName = "Alteração da definição recusada por citação de outro dado responde 422 na citação e não grava")]
    public async Task AlterarDefinicao_RecusadaPorCitacao_Retorna422NaCitacaoENaoGrava()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        string renda = CodigoUnico();
        Guid idDaRenda = await CadastrarAsync(client, DadoBooleano(renda));
        Guid idDoPerfil = await CadastrarDerivadoComRegraSobreAsync(client, renda);
        string perfil = await CodigoDoDadoAsync(client, idDoPerfil);

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{idDaRenda}/definicao", DefinicaoCategorica());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("errors").EnumerateArray().Select(static erro => erro.GetProperty("field").GetString())
            .Should().Contain($"citacoes.regrasPadrao.{perfil}");
        (await DominioRelidoEmOutroClienteAsync(idDaRenda)).Should().Be("SIM_OU_NAO", "a recusa descarta a alteração");
    }

    [Fact(DisplayName = "Alterar a definição de dado de sistema é recusado e dado inexistente é 404")]
    public async Task AlterarDefinicao_SistemaEInexistente()
    {
        using HttpClient client = Fixture.Factory.CreateClient();

        // A definição do dado de sistema é travada: COR_RACA é categórico, e o domínio não muda pela tela.
        await ConferirAsync(client, HttpMethod.Put, $"{Base}/{IdDeCorRaca}/definicao", DefinicaoBooleana(), HttpStatusCode.UnprocessableEntity);
        await ConferirAsync(client, HttpMethod.Put, $"{Base}/{Guid.NewGuid()}/definicao", DefinicaoCategorica(), HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Alteração da definição colidindo com outra escrita do mesmo dado responde 409 e não grava")]
    public async Task AlterarDefinicao_EscritaConcorrente_Retorna409()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await CadastrarAsync(client, DadoBooleano(CodigoUnico()));
        await using AsyncServiceScope escopo = Fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext concorrente = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await concorrente.Database.BeginTransactionAsync();
        int pid = await SegurarALinhaDoDadoAsync(concorrente, id);

        Task<HttpResponseMessage> alteracao = EnviarAsync(client, HttpMethod.Put, $"{Base}/{id}/definicao", DefinicaoCategorica());
        await ConcorrenciaTestHelpers.WaitForBlockedBackendAsync(Fixture.Factory, alteracao, [pid]);
        await transacao.CommitAsync();

        (await alteracao).StatusCode.Should().Be(HttpStatusCode.Conflict);
        using JsonDocument dado = await ObterAsync(client, id);
        Em(dado, "definicao", "dominio", "codigo").GetString().Should().Be("SIM_OU_NAO");
    }

    private static async Task<Guid> CadastrarDerivadoComValorEjaAsync(HttpClient client)
    {
        Guid id = await CadastrarAsync(client, DerivadoCategorico(), "/derivados");
        await AcrescentarValorAsync(client, id, "EJA", "Educação de jovens e adultos", 0);
        return id;
    }

    private static async Task<Guid> CadastrarDerivadoComRegraSobreAsync(HttpClient client, string dependencia)
    {
        Guid id = await CadastrarDerivadoComValorEjaAsync(client);
        object regras = new
        {
            regras = new[] { new { contribui = "EJA", quando = new[] { new[] { new { dado = dependencia, operador = "IGUAL", valor = true } } } } },
        };
        await ConferirAsync(client, HttpMethod.Put, $"{Base}/{id}/regras-padrao", regras, HttpStatusCode.NoContent);
        return id;
    }

    private async Task<string?> DominioRelidoEmOutroClienteAsync(Guid id)
    {
        using HttpClient outroCliente = Fixture.Factory.CreateClient();
        using JsonDocument dado = await ObterAsync(outroCliente, id);
        return Em(dado, "definicao", "dominio", "codigo").GetString();
    }

    private static async Task<string> CodigoDoDadoAsync(HttpClient client, Guid id)
    {
        using JsonDocument dado = await ObterAsync(client, id);
        return Em(dado, "codigo").GetString()!;
    }

    private static void ConferirRegraEja(JsonDocument dado, string dependencia)
    {
        JsonElement regra = Em(dado, "regrasPadrao").EnumerateArray().Single();
        regra.GetProperty("contribui").GetString().Should().Be("EJA");
        JsonElement condicao = regra.GetProperty("quando").EnumerateArray().Single().EnumerateArray().Single();
        condicao.GetProperty("dado").GetString().Should().Be(dependencia);
        condicao.GetProperty("operador").GetProperty("codigo").GetString().Should().Be("IGUAL");
        condicao.GetProperty("operador").GetProperty("rotulo").GetString().Should().Be(OperadoresDoDado.Rotulo(Operador.Igual, QuantidadeDeValores.ValorUnico));
        condicao.GetProperty("valor").GetBoolean().Should().BeTrue();
    }

    // A escrita concorrente segura a linha do dado sem commitar; a alteração lê o xmin antigo e
    // bloqueia ao gravar, e o commit torna o xmin que ela leu obsoleto.
    private static async Task<int> SegurarALinhaDoDadoAsync(UniPlusDbContext concorrente, Guid id)
    {
        await concorrente.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE configuracao.dados_do_candidato SET updated_at = now() WHERE id = {id}");
        return await ConcorrenciaTestHelpers.GetConnectionPidAsync(concorrente);
    }
}
