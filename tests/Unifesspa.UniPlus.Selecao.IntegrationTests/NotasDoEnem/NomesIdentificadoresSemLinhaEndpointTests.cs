namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;
using Outbox.Cascading.AcessoAosDadosDoProcesso;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class NomesIdentificadoresSemLinhaEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Listar_ConsultaNaUnidadeDaFase_ExibeNomeECpfMascarado()
    {
        Cenario cenario = await PrepararAsync();
        string pessoa = await PessoaDaBancaDeTeste.PrepararPessoaAsync(fixture, cenario, true, true);
        using HttpResponseMessage resposta = await ConsultarAsync(cenario, pessoa);
        string corpo = await CorpoAsync(resposta);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        JsonElement inscrito = documento.RootElement.EnumerateArray().Single();
        inscrito.GetProperty("id").GetGuid().Should().Be(cenario.Inscricoes[0]);
        inscrito.GetProperty("nome").GetProperty("valor").GetString().Should().Be(Pessoas[0].Nome);
        inscrito.GetProperty("cpf").GetProperty("valor").GetString().Should().Be(PessoaDaBancaDeTeste.CpfMascarado(Pessoas[0]));
        corpo.Should().NotContain(Pessoas[0].Cpf);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        ConferirRegistro(cenario);
    }

    [Fact]
    public async Task Listar_ConsultaSomenteNaUnidadeDona_OmiteNomeECpf()
    {
        Cenario cenario = await PrepararAsync();
        string pessoa = await PessoaDaBancaDeTeste.PrepararPessoaAsync(fixture, cenario, true, false);
        await ConcederAsync(pessoa, PermissaoSelecao.DadosIdentificadoresConsultar.Codigo, UnidadesDeTeste.Cga.OrigemId);
        using HttpResponseMessage resposta = await ConsultarAsync(cenario, pessoa);
        await ConferirOmissaoAsync(resposta, cenario);
    }

    [Fact]
    public async Task Listar_SomenteRevelarNaFase_OmiteNomeECpf()
    {
        Cenario cenario = await PrepararAsync();
        string pessoa = await PessoaDaBancaDeTeste.PrepararPessoaAsync(fixture, cenario, true, false);
        await ConcederAsync(pessoa, PermissaoSelecao.DadosIdentificadoresRevelar.Codigo, UnidadesDeTeste.Ceps.OrigemId);
        using HttpResponseMessage resposta = await ConsultarAsync(cenario, pessoa);
        await ConferirOmissaoAsync(resposta, cenario);
    }

    private void ConferirRegistro(Cenario cenario)
    {
        IReadOnlyList<RegistroDecisaoAcesso> registros = new DecisoesDeAcessoRegistradas(fixture).DosDados(cenario.Processo.ProcessoId, PermissaoSelecao.DadosIdentificadoresConsultar);
        registros.Select(r => r.InscricaoId).Should().BeEquivalentTo([cenario.Inscricoes[0]]);
        registros.Single().UnidadeProprietariaId.Should().Be(UnidadesDeTeste.Ceps.OrigemId);
        string conteudo = JsonSerializer.Serialize(registros);
        conteudo.Should().NotContain(Pessoas[0].Nome).And.NotContain(Pessoas[0].Cpf);
    }

    private async Task<Cenario> PrepararAsync()
    {
        Cenario cenario = await new CenarioDeNomesIdentificadores(fixture).ComClassificacaoAsync(
            () => new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync([0], [], unidadeDona: UnidadesDeTeste.Cga.OrigemId));
        await CifrarNomeAsync(cenario);
        return cenario;
    }

    private async Task CifrarNomeAsync(Cenario cenario)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IUniPlusEncryptionService cifrador = escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>();
        byte[] cifrado = await cifrador.EncryptAsync(SelecaoEncryptionKeys.IdentificadoresAesGcm, JsonSerializer.SerializeToUtf8Bytes(Pessoas[0].Nome));
        await db.RespostasDaInscricao.Where(r => r.InscricaoId == cenario.Inscricoes[0] && r.DadoCodigo == "NOME")
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ValorTexto, (string?)null).SetProperty(r => r.ValorCifrado, cifrado));
    }

    private async Task ConcederAsync(string pessoa, string permissao, Guid unidade)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [permissao]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, pessoa, perfil, EscopoDaConcessao.DaUnidade(unidade));
    }

    private async Task<HttpResponseMessage> ConsultarAsync(Cenario cenario, string pessoa)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        string rota = cenario.RotaDasInscricoesAindaSemLinha;
        return await PessoaDaBancaDeTeste.ConsultarAsync(cliente, rota, pessoa);
    }

    private static async Task<string> CorpoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        return corpo;
    }

    private static async Task ConferirOmissaoAsync(HttpResponseMessage resposta, Cenario cenario)
    {
        string corpo = await CorpoAsync(resposta);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        JsonElement inscrito = documento.RootElement.EnumerateArray().Single();
        inscrito.GetProperty("id").GetGuid().Should().Be(cenario.Inscricoes[0]);
        inscrito.TryGetProperty("nome", out _).Should().BeFalse();
        inscrito.TryGetProperty("cpf", out _).Should().BeFalse();
        corpo.Should().NotContain(Pessoas[0].Nome).And.NotContain(Pessoas[0].Cpf);
    }
}
