namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDoHistoricoDoEnvio;

/// <summary>O comprovante de um envio guarda os valores daquele envio, qualquer que seja o tipo do campo que o reenvio muda.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ComprovanteAnteriorNoReenvioTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDoHistoricoDoEnvio _cenario = new(fixture);

    [Fact(DisplayName = "Depois de mudar cada tipo de campo, o comprovante anterior ainda traz o valor antigo de cada um")]
    public async Task Reenvio_CadaTipoDeCampoAlterado_ConservaOComprovanteAnterior()
    {
        InscricaoRequest pedido = await _cenario.PrepararAsync(nameof(Reenvio_CadaTipoDeCampoAlterado_ConservaOComprovanteAnterior));
        await _cenario.EnviarAsync(pedido);

        await _cenario.EnviarAsync(TudoAlterado(pedido));

        await ConferirQueTudoMudouAsync();
        IReadOnlyList<ComprovanteInscricao> comprovantes = (await _cenario.Cenario.RelerAsync(_cenario.ProcessoId)).Comprovantes;
        comprovantes.Should().HaveCount(2);
        ComprovanteInscricao anterior = comprovantes.MinBy(static c => c.Instante)!;
        ConferirRespostas(anterior);
        ConferirPessoaDaFamilia(anterior);
        anterior.Aceites.Select(static a => a.Codigo).Should().BeEquivalentTo("DECLARACAO_VERACIDADE", TermoFacultativo);
    }

    private static InscricaoRequest TudoAlterado(InscricaoRequest pedido) =>
        ComFamilia(Com(pedido,
            ("NOME_MAE", "Joana Drumond"), (Edicoes, new[] { "2027" }), ("ENDERECO_RESIDENCIAL", Endereco("Rua Nova")),
            ("NATURALIDADE_MUNICIPIO", "1501402"), ("RG_NUMERO", "998877665"), ("IDENTIDADE_GENERO", "PESSOA_CIS")),
            ("membro-1", "5556667", "Madrasta")) with
        { Aceites = [pedido.Aceites![0]] };

    private async Task ConferirQueTudoMudouAsync() =>
        (await _cenario.HistoricoDoUltimoEnvioAsync()).Where(static h => h.Operacao == OperacaoDoHistoricoDaResposta.Gravado || h.Tipo == TipoDoValorDeResposta.Aceite)
            .Select(static h => h.DadoCodigo).Should().BeEquivalentTo(
                "NOME_MAE", Edicoes, "ENDERECO_RESIDENCIAL", "NATURALIDADE_MUNICIPIO", "RG_NUMERO", "IDENTIDADE_GENERO",
                "RG_NUMERO_MEMBRO", "PARENTESCO_MEMBRO_FAMILIA", TermoFacultativo);

    private static void ConferirRespostas(ComprovanteInscricao anterior)
    {
        anterior.Respostas["NOME_MAE"].GetString().Should().Be("Maria Drumond");
        anterior.Respostas[Edicoes].EnumerateArray().Select(static e => e.GetString()).Should().Equal("2024", "2025");
        anterior.Respostas["ENDERECO_RESIDENCIAL"].GetProperty("logradouro").GetString().Should().Be("Rua Exemplo");
        anterior.Respostas["NATURALIDADE_MUNICIPIO"].GetRawText().Should().Contain("1504208");
        anterior.RespostasSensiveis["RG_NUMERO"].GetString().Should().Be("1234567");
        anterior.RespostasSensiveis["IDENTIDADE_GENERO"].GetString().Should().Be("PREFIRO_NAO_INFORMAR");
        anterior.Respostas.Keys.Concat(anterior.RespostasSensiveis.Keys).Should().NotContain("CPF", "o comprovante não guarda o CPF da pessoa candidata");
    }

    private static void ConferirPessoaDaFamilia(ComprovanteInscricao anterior)
    {
        IReadOnlyDictionary<string, JsonElement> respostas = anterior.Grupos[Familia].Single().Respostas;
        respostas["PARENTESCO_MEMBRO_FAMILIA"].GetString().Should().Be("Mãe");
        respostas.Keys.Should().NotContain("RG_NUMERO_MEMBRO", "o número de documento das pessoas da família não fica em claro");
        anterior.RespostasSensiveis[$"{Familia}/membro-1/RG_NUMERO_MEMBRO"].GetString().Should().Be("7654321");
    }
}
