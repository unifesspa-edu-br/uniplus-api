namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class ManifestacaoNaRetificacaoTests
{
    private const string Cronograma = "\"cronograma\":{\"fases\":[{\"chave\":\"fase\",\"inicio\":\"2026-01-01T00:00:00Z\",\"fim\":\"2026-01-31T00:00:00Z\"}]}";
    private static string Documento(string? codigo, string extra = "") =>
        "{" + Cronograma + (codigo is null ? "" : ",\"manifestacaoDeInteresse\":\"" + codigo + "\"") + extra + "}";

    [Theory]
    [InlineData("UMA_VEZ", ManifestacaoDeInteresse.UmaVez)]
    [InlineData("CONFIRMA_A_CADA_CHAMADA", ManifestacaoDeInteresse.ConfirmaACadaChamada)]
    public async Task Retificar_ManifestacaoNaoPrevista_Inclui(string codigo, ManifestacaoDeInteresse esperada)
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        (Result resposta, _) = await Retificar(cenario, Documento(null), Documento(codigo));
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        cenario.EntradaCanonicalizada!.Processo.ManifestacaoDeInteresse.Should().Be(esperada);
    }

    [Theory]
    [InlineData("CONFIRMA_A_CADA_CHAMADA")]
    [InlineData(null)]
    public async Task Retificar_ManifestacaoPublicadaAlterada_Recusa(string? codigo)
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        processo.DefinirManifestacaoDeInteresse("UMA_VEZ");
        VersaoConfiguracao versao = Publicar(processo);
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, versao);
        ComManifestacaoPublicada(cenario, versao);
        (Result resposta, _) = await Retificar(cenario, Documento("UMA_VEZ"), Documento(codigo));
        resposta.Errors.Should().Contain(e => e.Field == "/manifestacaoDeInteresse" && e.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_CodigoDesconhecido_RecusaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        (Result resposta, _) = await Retificar(cenario, Documento(null), Documento("DESCONHECIDO"));
        resposta.Errors.Should().Contain(e => e.Field == "/manifestacaoDeInteresse" && e.Error.Code == ManifestacaoDeInteresseErrorCodes.CodigoDesconhecido);
        cenario.Processo.ManifestacaoDeInteresse.Should().BeNull();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_CodigoDesconhecidoEOutraAlteracao_OrdenaRecusas()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        (Result resposta, _) = await Retificar(cenario, Documento(null), Documento("DESCONHECIDO", ",\"classificacao\":{\"regra\":\"outra\"}"));
        resposta.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("/manifestacaoDeInteresse", ManifestacaoDeInteresseErrorCodes.CodigoDesconhecido),
            ("/classificacao", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
    }

    private static void ComManifestacaoPublicada(CenarioDeRetificacaoPublicada cenario, VersaoConfiguracao versao)
    {
        IRegistroCodecsEnvelope codecs = cenario.Servicos.Codecs;
        EnvelopeReidratado original = codecs.Reidratar(versao).Value!;
        ConfiguracaoPublicada c = original.Configuracao;
        ConfiguracaoPublicada publicada = new(c.Cronograma, c.Avaliacao, c.Vagas, c.Exigencias, c.Coleta, c.DivulgacaoETaxa, c.IdentificadorLegivel)
        { ManifestacaoDeInteresse = ManifestacaoDeInteresse.UmaVez };
        EnvelopeReidratado envelope = new(publicada, original.Dados, original.HashDocumento, original.FusoHorario,
            original.Retificacao, original.Conformidade, original.DadosDeCatalogo);
        codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(envelope));
    }

    private static CenarioDeRetificacaoPublicada Cenario()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComCronogramaPublicadoIgualAoDoProcesso();
        return cenario;
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> Retificar(CenarioDeRetificacaoPublicada cenario, string anterior, string enviado) =>
        cenario.Servicos.RetificarAsync(new RetificarProcessoSeletivoCommand(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado,
            "Inclusão de manifestação", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto()),
            EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), JsonNode.Parse(anterior)!.AsObject());
}
