namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class RecusasDasBancasNosEnvelopesPublicadosTests
{
    private static readonly string[] RecusasNovas =
    [
        "Banca.VotacaoNaoSeAplica", "Banca.FormaDeAtribuicaoObrigatoria",
        "Banca.CriterioDeAtribuicaoDoRecursoNaoSeAplica", "Banca.RedesignacaoDeRecursoNaoSeAplica",
    ];

    [Theory]
    [InlineData("psr-publicado-em-producao")]
    [InlineData("medicina-publicado-em-producao")]
    public void Conferir_EnvelopePublicado_NaoDisparaRecusasNovas(string assunto)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "historicos-prd", assunto + ".envelope.json"));
        string hashDoAto = JsonNode.Parse(bytes)!["hashesEdital"]!["hashSha256"]!.GetValue<string>();
        DocumentoCongelado documento = new(bytes, "0.0.59", PerfilCanonicoV1.Instancia.Algoritmo, hashDoAto);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(Guid.NewGuid(), documento, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);
        lido.IsSuccess.Should().BeTrue();
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(lido.Value!.Configuracao.Cronograma.CronogramaFases);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(lido.Value.Configuracao.Avaliacao.Etapas);
        ConferenciaDasBancas.ConferirRegrasDeDeliberacao(cronograma, etapas).Select(static causa => causa.Error.Code).Should().NotContain(RecusasNovas);
        ConferenciaDasDeclaracoesDoRecurso.Conferir(cronograma, etapas).Select(static causa => causa.Error.Code).Should().NotContain(RecusasNovas);
    }
}
