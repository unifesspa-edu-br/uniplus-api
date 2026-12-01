namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComMatrizDaLeiDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.PublicacaoDoProcessoDeTeste;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class EnderecoNoRascunhoEEnvioTests(InscricaoDbFixture fixture)
{
    private const string Campo = "ENDERECO_RESIDENCIAL";
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Fact]
    public async Task Salvar_EnderecoIncompleto_GravaORascunho()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoComAMatrizNormativa(nameof(Salvar_EnderecoIncompleto_GravaORascunho));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, OpcoesDaOrigemEscolar());
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        InscricaoRequest pedido = PedidoDeEnvio(processo, new Dictionary<string, JsonElement>());
        Dictionary<string, JsonElement> respostas = new(pedido.Respostas!, StringComparer.Ordinal) { [Campo] = Endereco(null, null) };
        pedido = pedido with { Respostas = respostas };

        Result<InscricaoDto> resultado = await _cenario.SalvarAsync(db, processoId, pedido, etag);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Formulario.Respostas[Campo].GetProperty("cep").GetString().Should().Be("99999000");
    }

    [Fact]
    public async Task Enviar_EnderecoSemNumero_Aceita()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoComAMatrizNormativa(nameof(Enviar_EnderecoSemNumero_Aceita));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, OpcoesDaOrigemEscolar());
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        Dictionary<string, JsonElement> respostas = RespostasDaOrigemEDasCotas(OrigemEscolar.SomentePublica, ep: true, ppi: true, renda: true);
        respostas[Campo] = Endereco("Rua Exemplo", "Bairro Modelo");

        Result<ReciboDaInscricaoDto> resultado = await _cenario.EnviarAsync(db, processoId, PedidoDeEnvio(processo, respostas), etag, "00000101");

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message ?? string.Join("; ", resultado.Errors.Select(static e => e.Error.Message)));
    }

    private static JsonElement Endereco(string? logradouro, string? bairro) => JsonSerializer.SerializeToElement(new
    {
        cep = "99999-000",
        logradouro,
        bairro,
        cidade = new { codigoIbge = "1504208", uf = "PA" },
    });
}
