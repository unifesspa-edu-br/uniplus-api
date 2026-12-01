namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.PublicacaoDoProcessoDeTeste;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class EnderecoEmDoisFormulariosTests(InscricaoDbFixture fixture)
{
    private const string Campo = "CAMPO_DO_COMPLEMENTO";
    private const string Endereco = "ENDERECO_RESIDENCIAL";
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Fact]
    public async Task Salvar_SegundoFormulario_PreservaCadaComponenteDoEnderecoDoPrimeiro()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosObrigatorios(nameof(Salvar_SegundoFormulario_PreservaCadaComponenteDoEnderecoDoPrimeiro), ("COMPLEMENTO_DA_INSCRICAO", Campo));
        InscricaoRequest pedido = PedidoDeEnvio(processo, new Dictionary<string, JsonElement>());
        JsonElement endereco = JsonSerializer.SerializeToElement(new { cep = "68500000", logradouro = "Rua ficticia", numero = "42", cidade = new { codigoIbge = "1504208", uf = "PA" } });
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (Guid id, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, id);
        InscricaoDto primeira = await SalvarAsync(id, pedido with { Respostas = new Dictionary<string, JsonElement> { [Endereco] = endereco }, Grupos = new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(), Aceites = [] }, etag);
        ConferirJson(primeira.Formulario.Respostas[Endereco]);
        InscricaoDto segunda = await SalvarAsync(id, pedido with { Respostas = new Dictionary<string, JsonElement> { [Campo] = JsonSerializer.SerializeToElement("resposta ficticia") }, Grupos = new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(), Aceites = [] }, primeira.ETag);
        ConferirJson(segunda.Formulario.Respostas[Endereco]);
        await ConferirBancoAsync(segunda.Id);
    }

    private async Task<InscricaoDto> SalvarAsync(Guid processo, InscricaoRequest pedido, string etag)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        Result<InscricaoDto> resultado = await _cenario.SalvarAsync(db, processo, pedido, etag);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message ?? string.Join("; ", resultado.Errors.Select(static e => e.Error.Message)));
        return resultado.Value!;
    }

    private async Task ConferirBancoAsync(Guid id)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        EnderecoDaInscricaoRecord linha = await db.Set<EnderecoDaInscricaoRecord>().AsNoTracking().SingleAsync(e => e.InscricaoId == id && e.DadoCodigo == Endereco);
        ConferirLinha(linha);
    }

    private static void ConferirLinha(EnderecoDaInscricaoRecord linha)
    {
        linha.Cep.Should().Be("68500000");
        linha.Logradouro.Should().Be("Rua ficticia");
        linha.Numero.Should().Be("42");
        linha.Complemento.Should().BeNull();
        linha.Bairro.Should().BeNull();
        linha.Distrito.Should().BeNull();
        linha.MunicipioCodigoIbge.Should().Be("1504208");
        linha.MunicipioNome.Should().BeNull();
        linha.Uf.Should().Be("PA");
        ConferirLocalizacao(linha);
    }

    private static void ConferirLocalizacao(EnderecoDaInscricaoRecord linha)
    {
        linha.Latitude.Should().BeNull();
        linha.Longitude.Should().BeNull();
        linha.NivelResolucao.Should().BeNull();
        linha.Procedencia.Should().BeNull();
        linha.CepConfirmado.Should().BeNull();
    }

    private static void ConferirJson(JsonElement endereco)
    {
        endereco.GetProperty("cep").GetString().Should().Be("68500000");
        endereco.GetProperty("logradouro").GetString().Should().Be("Rua ficticia");
        endereco.GetProperty("numero").GetString().Should().Be("42");
        foreach (string componente in new[] { "complemento", "bairro", "distrito", "latitude", "longitude", "nivelResolucao", "origem", "cepConfirmado" })
        {
            (!endereco.TryGetProperty(componente, out JsonElement valor) || valor.ValueKind == JsonValueKind.Null).Should().BeTrue(componente);
        }
        JsonElement cidade = endereco.GetProperty("cidade");
        cidade.GetProperty("codigoIbge").GetString().Should().Be("1504208");
        cidade.GetProperty("uf").GetString().Should().Be("PA");
        (!cidade.TryGetProperty("nome", out JsonElement nome) || nome.ValueKind == JsonValueKind.Null).Should().BeTrue();
    }
}
