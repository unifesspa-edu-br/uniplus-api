namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ComparacaoDasExigenciasPublicadasTests
{
    private const string Lista = "/documentosExigidos/exigencias";
    private readonly Dictionary<string, ExigenciaJaPublicada> _publicadas = new(StringComparer.Ordinal);
    private readonly IProjecaoDaVersaoPublicada _projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
    private readonly VersaoConfiguracao _antiga = VersaoConfiguracao.Abrir(Guid.NewGuid(), Congelado(), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
    private static DocumentoCongelado Congelado() => new([1], "0.0.57", "canonical-json/sha256@v1", new string('a', 64));
    private static JsonObject Documento(string partes) => (JsonObject)JsonNode.Parse($$$"""{"documentosExigidos":{"exigencias":[{{{partes}}}]}}""")!;
    private static string Exigencia(string chave, bool obrigatorio) => $$"""{"chave":"{{chave}}","obrigatorio":{{obrigatorio.ToString().ToLowerInvariant()}}}""";

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void CompararComAsJaPublicadas_ExigenciaReincluida_ComparaComUltimaVersao(bool obrigatorio, int quantidade)
    {
        VersaoConfiguracao atual = Preparar(true);
        JsonObject enviado = Documento(Exigencia("outra", true) + "," + Exigencia("anterior", obrigatorio));
        ComparacaoComAVersaoBase comparacao = Comparacao();
        AlteracoesDoDocumento resultado = comparacao.CompararComAsJaPublicadas(atual, enviado, new(_publicadas, new Dictionary<string, VersaoConfiguracao>(StringComparer.Ordinal)), comparacao.Comparar(atual, enviado));
        resultado.Itens.Where(item => item.Chave == "anterior").Should().HaveCount(quantidade);
        resultado.Itens.Should().Contain(item => item.Chave == "anterior" && item.Tipo == TipoDaAlteracao.ParteIncluida);
        if (!obrigatorio) resultado.Itens.Should().Contain(item => item.Tipo == TipoDaAlteracao.CampoAlterado && item.Ponteiro == Lista + "/1/obrigatorio");
    }

    [Fact]
    public void CompararComAsJaPublicadas_ChaveNuncaPublicada_SomenteIncluiParte()
    {
        VersaoConfiguracao atual = Preparar(false);
        JsonObject enviado = Documento(Exigencia("nova", true));
        ComparacaoComAVersaoBase comparacao = Comparacao();
        AlteracoesDoDocumento resultado = comparacao.CompararComAsJaPublicadas(atual, enviado, new(_publicadas, new Dictionary<string, VersaoConfiguracao>(StringComparer.Ordinal)), comparacao.Comparar(atual, enviado));
        resultado.Itens.Should().ContainSingle().Which.Tipo.Should().Be(TipoDaAlteracao.ParteIncluida);
    }

    private VersaoConfiguracao Preparar(bool publicada)
    {
        VersaoConfiguracao atual = VersaoConfiguracao.Suceder(_antiga, Congelado(), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        _projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(call => Result<JsonObject>.Success(
            call.Arg<VersaoPublicada>().Numero == _antiga.NumeroVersao ? Documento(Exigencia("anterior", true)) : Documento("")));
        if (publicada) _publicadas["anterior"] = new(DocumentoExigidoDeTeste.Novo().Criar().Value!.Id, _antiga);
        return atual;
    }

    private ComparacaoComAVersaoBase Comparacao() => new(_projecao, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave());
}
