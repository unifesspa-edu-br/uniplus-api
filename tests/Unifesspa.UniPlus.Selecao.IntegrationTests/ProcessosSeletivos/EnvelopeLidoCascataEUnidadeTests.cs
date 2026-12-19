namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Security.Cryptography;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class EnvelopeLidoCascataEUnidadeTests
{
    [Fact]
    public void Reidratar_CascataCompleta_ConservaFallbackEDestinos()
    {
        JsonObject envelope = LerFixture("envelope-cascata.json", "893c962fefdc5eb7b44b73771baa21ee54c83b7cfa77b615f4d75e527cae3dec");
        LeitorEnvelope leitor = new(VersoesDoEnvelope.Versao0064);
        ConfiguracaoCascataRemanejamento? cascata = LeituraDaCascata.LerCascataRemanejamento(leitor, envelope);
        leitor.Falhou.Should().BeFalse();
        cascata.Should().NotBeNull();
        cascata!.FallbackCodigo.Should().Be("AC");
        cascata.Destinos.Should().HaveCount(56);
        cascata.Destinos.Select(destino => (destino.ModalidadeOrigemCodigo, destino.Ordem, destino.ModalidadeDestinoCodigo))
            .Should().BeEquivalentTo(DestinosDaFixture(envelope));
        envelope.ContainsKey("preenchimentoDasVagas").Should().BeFalse();
    }

    [Fact]
    public void Reidratar_CascataAusente_ConservaAAusencia()
    {
        JsonObject envelope = LerFixture("historicos-0.0.64/envelope.json", "5cb75fb530886999437ba22fa9b8838fcc9399e22d49a1186f354a693b4ca15f");
        LeitorEnvelope leitor = new(VersoesDoEnvelope.Versao0064);
        envelope["ordemDeRemanejamento"]!["presente"]!.GetValue<bool>().Should().BeFalse();
        LeituraDaCascata.LerCascataRemanejamento(leitor, envelope).Should().BeNull();
        leitor.Falhou.Should().BeFalse();
        envelope.ContainsKey("preenchimentoDasVagas").Should().BeFalse();
    }

    private static JsonObject LerFixture(string nome, string resumo)
    {
        string caminho = Path.Join(AppContext.BaseDirectory, "ProcessosSeletivos", "Fixtures", nome);
        byte[] bytes = File.ReadAllBytes(caminho);
        // A versão publicada não é reescrita; seus bytes são a evidência.
        Convert.ToHexStringLower(SHA256.HashData(bytes)).Should().Be(resumo);
        return JsonNode.Parse(bytes)!.AsObject();
    }

    private static IEnumerable<(string, int, string)> DestinosDaFixture(JsonObject envelope) =>
        envelope["ordemDeRemanejamento"]!["ordens"]!.AsArray().SelectMany(origem =>
            origem!["destinos"]!.AsArray().Select((destino, indice) =>
                (origem["origem"]!.GetValue<string>(), indice + 1, destino!.GetValue<string>())));

    [Fact]
    public void Recodificar_UnidadeAdministradora_ConservaIdentidadeESigla()
    {
        ProcessoSeletivo processo = ExemploDeProcessoSeletivoProcessoRico.ProcessoRico();
        SnapshotCanonico congelado = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(ExemploDeProcessoSeletivoEntrada.Entrada(processo));
        ApoioDoEnvelopeCodec.Envelope(congelado)["identidadesUnidade"]!["administradora"]!["origemId"]!.GetValue<Guid>()
            .Should().Be(processo.UnidadeAdministradoraOrigemId);
        ApoioDoEnvelopeCodec.Envelope(congelado)["identidadesUnidade"]!["administradora"]!["sigla"]!.GetValue<string>()
            .Should().Be(processo.Identidade.UnidadeAdministradora!.Sigla);

        EnvelopeReidratado lido = FidelidadeDoEnvelopeDeTeste.Conferir(processo,
            ExemploDeProcessoSeletivoEntrada.VersaoDeAbertura(processo, congelado.Bytes), congelado);
        ProcessoSeletivo candidata = ProcessoDoGrafoLidoDeTeste.Criar(processo, lido.Configuracao);
        candidata.UnidadeAdministradoraOrigemId.Should().Be(processo.UnidadeAdministradoraOrigemId);
        candidata.Identidade.UnidadeAdministradora!.Sigla.Should().Be(processo.Identidade.UnidadeAdministradora!.Sigla);
    }
}
