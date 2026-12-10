namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Paginacao;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDoRascunho;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.ClienteDoRascunhoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class CadastroDoProcessoDoRascunhoEndpointTests(CascadingFixture fixture) : IAsyncLifetime, IAsyncDisposable
{
    private const string Conta = "conta.cadastro.teste";
    private const string OutraConta = "conta.outra.unidade.teste";
    private const string ContaPublicadora = "conta.publicadora.teste";
    private readonly CenarioDaPublicacaoDoRascunho _cenario = new(fixture);

    public async Task InitializeAsync()
    {
        await _cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        await _cenario.ConcederConfigurarEPublicarAsync(OutraConta, UnidadesDeTeste.Cga.OrigemId);
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, ContaPublicadora);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.ProcessosPublicar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, ContaPublicadora, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
    }

    Task IAsyncLifetime.DisposeAsync() => _cenario.DisposeAsync().AsTask();

    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Fact]
    public async Task Cadastrar_RascunhoCompleto_CriaProcessoLegivelEConsomeRascunho()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta);
        using HttpResponseMessage resposta = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post, $"{Rota}/{rascunho.Id}/cadastro", ifMatch: "\"1\"", chave: Guid.CreateVersion7().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.Location!.ToString().Should().EndWith($"/processos-seletivos/{rascunho.Id}");
        resposta.Headers.ETag.Should().BeNull();
        (await Corpo(resposta)).GetProperty("id").GetGuid().Should().Be(rascunho.Id);
        (await _cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(1, 0, 0, 0, 0));
        using HttpResponseMessage processo = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Get, $"/api/selecao/processos-seletivos/{rascunho.Id}");
        processo.StatusCode.Should().Be(HttpStatusCode.OK);
        (await EncontrarNaListagemAsync(rascunho.Id)).Should().BeFalse();
        await DocumentoDoEditalPermaneceAsync(rascunho);
    }

    [Fact]
    public async Task Cadastrar_MesmaChaveEOutraChave_ReproduzSucessoERecusaCadastroRepetido()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta);
        string chave = Guid.CreateVersion7().ToString();
        using HttpResponseMessage primeira = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post, $"{Rota}/{rascunho.Id}/cadastro", ifMatch: "\"1\"", chave: chave);
        using HttpResponseMessage repetida = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post, $"{Rota}/{rascunho.Id}/cadastro", ifMatch: "\"1\"", chave: chave);
        using HttpResponseMessage outra = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post, $"{Rota}/{rascunho.Id}/cadastro", ifMatch: "\"1\"", chave: Guid.CreateVersion7().ToString());
        primeira.StatusCode.Should().Be(HttpStatusCode.Created);
        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
        (await Corpo(repetida)).GetProperty("id").GetGuid().Should().Be(rascunho.Id);
        repetida.Headers.Location.Should().Be(primeira.Headers.Location);
        outra.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Corpo(outra)).GetProperty("code").GetString().Should().Be("uniplus.selecao.rascunho_de_processo_seletivo.ja_cadastrado");
    }

    [Theory]
    [InlineData(null, "chave", HttpStatusCode.PreconditionRequired)]
    [InlineData("\"6\"", "chave", HttpStatusCode.PreconditionFailed)]
    [InlineData("invalido", "chave", HttpStatusCode.BadRequest)]
    [InlineData("\"1\"", null, HttpStatusCode.BadRequest)]
    public async Task Cadastrar_CabecalhosInvalidos_RecusaSemGravar(string? revisao, string? chave, HttpStatusCode esperado)
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta);
        using HttpResponseMessage resposta = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post, $"{Rota}/{rascunho.Id}/cadastro", ifMatch: revisao, chave: chave);
        resposta.StatusCode.Should().Be(esperado, await resposta.Content.ReadAsStringAsync());
        (await _cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(0, 0, 0, 0, 1));
    }

    [Theory]
    [InlineData(OutraConta)]
    [InlineData(ContaPublicadora)]
    public async Task Cadastrar_SemPermissaoDeConfigurar_RecusaSemExporDocumento(string conta)
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta);
        using HttpResponseMessage resposta = await _cenario.Cliente.EnviarAsync(conta, HttpMethod.Post, $"{Rota}/{rascunho.Id}/cadastro", ifMatch: "\"1\"", chave: Guid.CreateVersion7().ToString());
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        corpo.Should().NotContain(conta).And.NotContain(rascunho.Documento["identificacao"]!["nome"]!.GetValue<string>());
        (await _cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(0, 0, 0, 0, 1));
    }

    [Fact]
    public async Task Cadastrar_IdentificadorEmUso_RecusaSemConsumirRascunho()
    {
        RascunhoPronto primeiro = await _cenario.CriarRascunhoCompletoAsync(Conta);
        string identificador = primeiro.Documento["identificacao"]!["identificadorLegivel"]!.GetValue<string>();
        RascunhoPronto segundo = await _cenario.CriarRascunhoCompletoAsync(Conta, documento => documento["identificacao"]!["identificadorLegivel"] = identificador);
        using HttpResponseMessage criado = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post, $"{Rota}/{primeiro.Id}/cadastro", ifMatch: "\"1\"", chave: Guid.CreateVersion7().ToString());
        criado.StatusCode.Should().Be(HttpStatusCode.Created);
        using HttpResponseMessage resposta = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post, $"{Rota}/{segundo.Id}/cadastro", ifMatch: "\"1\"", chave: Guid.CreateVersion7().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Corpo(resposta)).GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.identificador_legivel_em_uso");
        (await _cenario.ContarAsync(segundo.Id)).Should().Be(new ContagemDaPublicacao(0, 0, 0, 0, 1));
    }

    [Fact]
    public async Task Cadastrar_IdentificacaoIncompleta_ListaCausasSemConsumirRascunho()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, documento =>
        {
            documento["identificacao"]!.AsObject().Remove("nome");
            documento["identificacao"]!.AsObject().Remove("localidadeCodigoIbge");
        });
        using HttpResponseMessage resposta = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post, $"{Rota}/{rascunho.Id}/cadastro", ifMatch: "\"1\"", chave: Guid.CreateVersion7().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement[] erros = [.. (await Corpo(resposta)).GetProperty("errors").EnumerateArray()];
        erros.Select(erro => erro.GetProperty("field").GetString()).Should().Contain(["/identificacao/nome", "/identificacao/localidadeCodigoIbge"]);
        (await _cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(0, 0, 0, 0, 1));
    }

    [Fact]
    public async Task Cadastrar_ComAnexosEDocumentos_PreservaListagensEArquivos()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta);
        Guid anexo = await SemearAnexoAsync(rascunho.Id);
        string endereco = $"/api/selecao/processos-seletivos/{rascunho.Id}";
        using HttpResponseMessage definido = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Put, $"{endereco}/edital/anexos", $$"""{"anexos":[{"documentoId":"{{anexo}}","nome":"Anexo"}]}""");
        definido.StatusCode.Should().Be(HttpStatusCode.OK, await definido.Content.ReadAsStringAsync());
        JsonElement anexos = await ListarAsync($"{endereco}/edital/anexos");
        JsonElement documentos = await ListarAsync($"{endereco}/documentos-a-publicar");
        anexos.EnumerateArray().Should().ContainSingle(item => item.GetProperty("documentoId").GetGuid() == anexo);
        documentos.EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).Should().Contain([rascunho.DocumentoDoEditalId, anexo]);
        await CadastrarAsync(rascunho.Id);
        JsonNode.DeepEquals(JsonNode.Parse(anexos.GetRawText()), JsonNode.Parse((await ListarAsync($"{endereco}/edital/anexos")).GetRawText())).Should().BeTrue();
        JsonNode.DeepEquals(JsonNode.Parse(documentos.GetRawText()), JsonNode.Parse((await ListarAsync($"{endereco}/documentos-a-publicar")).GetRawText())).Should().BeTrue();
        await ConferirArquivosAsync(rascunho, anexo);
    }

    private async Task<Guid> SemearAnexoAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar documento = EnviosPendentesDeTeste.Documento(processo, finalidade: FinalidadeDoDocumento.AnexoDoEdital);
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        banco.DocumentosAPublicar.Add(documento);
        await banco.SaveChangesAsync();
        return documento.Id;
    }

    private async Task ConferirArquivosAsync(RascunhoPronto rascunho, Guid anexo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar[] documentos = await banco.DocumentosAPublicar.AsNoTracking().Where(d => d.ProcessoSeletivoId == rascunho.Id).ToArrayAsync();
        documentos.Select(d => d.Id).Should().Contain([rascunho.DocumentoDoEditalId, anexo]);
        documentos.Should().OnlyContain(d => d.ObjectKeyConfirmado != null && d.ProcessoSeletivoId == rascunho.Id);
    }

    [Fact]
    public async Task Cadastrar_ProcessoComMotivo_LeituraPreservaEscolha()
    {
        string codigo = await MotivoDoCadastroDeTeste.SemearAsync(fixture.Factory.Services);
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, documento =>
            MotivoDoCadastroDeTeste.Incluir(documento, codigo));
        await CadastrarAsync(rascunho.Id);
        JsonElement motivos = await ListarAsync($"/api/selecao/processos-seletivos/{rascunho.Id}/motivos-de-decisao");
        motivos.EnumerateArray().Should().ContainSingle(motivo => motivo.GetProperty("codigo").GetString() == codigo);
        JsonElement processo = await ListarAsync($"/api/selecao/processos-seletivos/{rascunho.Id}");
        string chave = rascunho.Documento["cronograma"]!["fases"]![0]!["chave"]!.GetValue<string>();
        Guid fase = processo.GetProperty("cronogramaFases").EnumerateArray().Single(item => item.GetProperty("chave").GetString() == chave).GetProperty("tipoFase").GetProperty("origemId").GetGuid();
        motivos.EnumerateArray().Should().ContainSingle(motivo => motivo.GetProperty("codigo").GetString() == codigo && motivo.GetProperty("lugar").GetProperty("tipoFaseOrigemId").GetGuid() == fase);
        await PublicacaoRecusaTipoNaoDeclaradoAsync(rascunho);
    }

    private async Task PublicacaoRecusaTipoNaoDeclaradoAsync(RascunhoPronto rascunho)
    {
        using HttpResponseMessage resposta = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{rascunho.Id}/publicacao", CorpoDaPublicacao(rascunho.DocumentoDoEditalId), chave: Guid.CreateVersion7().ToString());
        await ConferirRecusaAsync(resposta, "tipo_de_decisao_nao_declarado");
    }

    [Fact]
    public async Task Cadastrar_MotivoDesativadoDepoisDoRascunho_RecusaSemCriarProcesso()
    {
        string codigo = await MotivoDoCadastroDeTeste.SemearAsync(fixture.Factory.Services);
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, documento => MotivoDoCadastroDeTeste.Incluir(documento, codigo));
        await MotivoDoCadastroDeTeste.DesativarAsync(fixture.Factory.Services, codigo);
        using HttpResponseMessage resposta = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post,
            $"{Rota}/{rascunho.Id}/cadastro", ifMatch: "\"1\"", chave: Guid.CreateVersion7().ToString());
        await ConferirRecusaAsync(resposta, "motivo_desativado");
        (await _cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(0, 0, 0, 0, 1));
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, string codigo)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        JsonElement[] erros = [.. (await Corpo(resposta)).GetProperty("errors").EnumerateArray()];
        erros.Should().Contain(erro => erro.GetProperty("code").GetString()!.EndsWith("." + codigo, StringComparison.Ordinal)
            && erro.GetProperty("field").GetString() == "/motivosDeDecisao/0");
    }

    [Fact]
    public async Task Cadastrar_GravarTaxa_LeituraRetornaConfiguracaoEditadaEPartesDoDocumento()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta);
        await CadastrarAsync(rascunho.Id);
        string endereco = $"/api/selecao/processos-seletivos/{rascunho.Id}";
        using HttpResponseMessage gravacao = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Put, $"{endereco}/taxa-inscricao", "{\"cobra\":true,\"valor\":50,\"fundamentos\":[\"CADASTRO_UNICO\"]}", chave: Guid.CreateVersion7().ToString());
        gravacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await gravacao.Content.ReadAsStringAsync());
        JsonElement configuracao = await ListarAsync(endereco);
        configuracao.GetProperty("configuracaoTaxaInscricao").GetProperty("cobra").GetBoolean().Should().BeTrue();
        configuracao.GetProperty("nome").GetString().Should().Be(rascunho.Documento["identificacao"]!["nome"]!.GetValue<string>());
        configuracao.GetProperty("cronogramaFases").GetArrayLength().Should().Be(rascunho.Documento["cronograma"]!["fases"]!.AsArray().Count);
    }

    private async Task CadastrarAsync(Guid id)
    {
        using HttpResponseMessage resposta = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post, $"{Rota}/{id}/cadastro", ifMatch: "\"1\"", chave: Guid.CreateVersion7().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private async Task<JsonElement> ListarAsync(string endereco)
    {
        using HttpResponseMessage resposta = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Get, endereco);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return await Corpo(resposta);
    }

    private async Task DocumentoDoEditalPermaneceAsync(RascunhoPronto rascunho)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await banco.DocumentosAPublicar.CountAsync(documento => documento.Id == rascunho.DocumentoDoEditalId && documento.ProcessoSeletivoId == rascunho.Id)).Should().Be(1);
    }

    private async Task<bool> EncontrarNaListagemAsync(Guid id)
    {
        string? endereco = Rota;
        while (endereco is not null)
        {
            using HttpResponseMessage resposta = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Get, endereco);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK);
            if ((await Corpo(resposta)).EnumerateArray().Any(item => item.GetProperty("id").GetGuid() == id))
                return true;
            string? proximo = LinkDePaginacao.Proximo(resposta);
            endereco = proximo is null ? null : new Uri(proximo, UriKind.Absolute).PathAndQuery;
        }
        return false;
    }
}
