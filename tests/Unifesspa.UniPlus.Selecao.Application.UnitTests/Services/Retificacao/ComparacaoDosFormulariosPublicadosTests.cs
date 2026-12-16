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

using Xunit;

public sealed class ComparacaoDosFormulariosPublicadosTests
{
    [Theory]
    [InlineData("X", true, 1)]
    [InlineData("Y", true, 2)]
    [InlineData("Y", false, 1)]
    public void CompararComAsJaPublicadas_FormularioReincluido_ComparaQuandoPublicado(string titulo, bool publicada, int quantidade)
    {
        VersaoConfiguracao antiga = Versao();
        VersaoConfiguracao atual = VersaoConfiguracao.Suceder(antiga, Congelado(), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(call => Result<JsonObject>.Success(
            call.Arg<VersaoPublicada>().Numero == antiga.NumeroVersao ? Documento("X") : Documento(null)));
        ComparacaoComAVersaoBase comparacao = new(projecao, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave());
        JsonObject enviado = Documento(titulo);
        Dictionary<string, VersaoConfiguracao> formularios = new(StringComparer.Ordinal);
        if (publicada) formularios["A"] = antiga;
        AlteracoesDoDocumento resultado = comparacao.CompararComAsJaPublicadas(atual, enviado, new(new Dictionary<string, ExigenciaJaPublicada>(), formularios), comparacao.Comparar(atual, enviado));
        resultado.Itens.Should().HaveCount(quantidade);
        AlteracoesAceitasNaRetificacao.Conferir(resultado).Should().HaveCount(quantidade - 1);
        if (quantidade == 2) resultado.Itens.Should().Contain(item => item.Bloco == "/formularios" && item.Chave == "A" && item.Ponteiro == "/formularios/0/titulo" && item.Tipo == TipoDaAlteracao.CampoAlterado);
    }

    [Fact]
    public void CompararComAsJaPublicadas_TresVersoes_UsaUltimaEmQueConstou()
    {
        VersaoConfiguracao primeira = Versao();
        VersaoConfiguracao segunda = VersaoConfiguracao.Suceder(primeira, Congelado(), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        VersaoConfiguracao terceira = VersaoConfiguracao.Suceder(segunda, Congelado(), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(call => Result<JsonObject>.Success(
            Documento(call.Arg<VersaoPublicada>().Numero == primeira.NumeroVersao ? "X" : call.Arg<VersaoPublicada>().Numero == segunda.NumeroVersao ? "Y" : null)));
        ComparacaoComAVersaoBase comparacao = new(projecao, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave());
        JsonObject enviado = Documento("Y");
        PartesJaPublicadasLidas publicadas = new(new Dictionary<string, ExigenciaJaPublicada>(), new Dictionary<string, VersaoConfiguracao> { ["A"] = segunda });
        AlteracoesDoDocumento resultado = comparacao.CompararComAsJaPublicadas(terceira, enviado, publicadas, comparacao.Comparar(terceira, enviado));
        resultado.Itens.Should().ContainSingle().Which.Tipo.Should().Be(TipoDaAlteracao.ParteIncluida);
    }

    [Fact]
    public void CompararComAsJaPublicadas_FormularioForaDoFim_ComparaCampos()
    {
        VersaoConfiguracao antiga = Versao();
        VersaoConfiguracao atual = VersaoConfiguracao.Suceder(antiga, Congelado(), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(call => Result<JsonObject>.Success(
            call.Arg<VersaoPublicada>().Numero == antiga.NumeroVersao ? Documento("X") : DocumentoComOutro()));
        ComparacaoComAVersaoBase comparacao = new(projecao, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave());
        JsonObject enviado = Documento("Y");
        ((JsonArray)enviado["formularios"]!).Add(new JsonObject { ["codigo"] = "B", ["titulo"] = "B" });
        PartesJaPublicadasLidas publicadas = new(new Dictionary<string, ExigenciaJaPublicada>(), new Dictionary<string, VersaoConfiguracao> { ["A"] = antiga });
        AlteracoesDoDocumento resultado = comparacao.CompararComAsJaPublicadas(atual, enviado, publicadas, comparacao.Comparar(atual, enviado));
        resultado.Itens.Should().Contain(item => item.Chave == "A" && item.Tipo == TipoDaAlteracao.ParteIncluidaForaDoFim);
        resultado.Itens.Should().Contain(item => item.Chave == "A" && item.Tipo == TipoDaAlteracao.CampoAlterado && item.Ponteiro == "/formularios/0/titulo");
    }

    [Fact]
    public void CompararComAsJaPublicadas_ExigenciaEFormularioReincluidos_ComparaAmbos()
    {
        VersaoConfiguracao antiga = Versao();
        VersaoConfiguracao atual = VersaoConfiguracao.Suceder(antiga, Congelado(), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(call => Result<JsonObject>.Success(
            DocumentoComExigencia(call.Arg<VersaoPublicada>().Numero == antiga.NumeroVersao ? "X" : null)));
        ComparacaoComAVersaoBase comparacao = new(projecao, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave());
        JsonObject enviado = DocumentoComExigencia("Y");
        PartesJaPublicadasLidas publicadas = new(new Dictionary<string, ExigenciaJaPublicada> { ["E"] = new(Guid.NewGuid(), antiga) },
            new Dictionary<string, VersaoConfiguracao> { ["A"] = antiga });
        AlteracoesDoDocumento resultado = comparacao.CompararComAsJaPublicadas(atual, enviado, publicadas, comparacao.Comparar(atual, enviado));
        resultado.Itens.Should().Contain(item => item.Chave == "A" && item.Tipo == TipoDaAlteracao.CampoAlterado);
        resultado.Itens.Should().Contain(item => item.Chave == "E" && item.Tipo == TipoDaAlteracao.CampoAlterado);
    }

    private static JsonObject DocumentoComExigencia(string? titulo)
    {
        JsonObject documento = Documento(titulo);
        documento["documentosExigidos"] = new JsonObject { ["exigencias"] = titulo is null ? new JsonArray() : new JsonArray(new JsonObject { ["chave"] = "E", ["titulo"] = titulo }) };
        return documento;
    }

    private static JsonObject DocumentoComOutro() => new() { ["formularios"] = new JsonArray(new JsonObject { ["codigo"] = "B", ["titulo"] = "B" }) };

    private static DocumentoCongelado Congelado() => new([1], "0.0.57", "canonical-json/sha256@v1", new string('a', 64));
    private static VersaoConfiguracao Versao() => VersaoConfiguracao.Abrir(Guid.NewGuid(), Congelado(), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
    private static JsonObject Documento(string? titulo) => new() { ["formularios"] = titulo is null ? new JsonArray() : new JsonArray(new JsonObject { ["codigo"] = "A", ["titulo"] = titulo }) };
}
