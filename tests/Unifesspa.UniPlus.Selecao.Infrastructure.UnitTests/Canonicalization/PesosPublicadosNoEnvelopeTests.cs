namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoCongelado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class PesosPublicadosNoEnvelopeTests
{
    [Theory]
    [InlineData("12.5000", "1000.0000", """{"quadroPesoAreaEnem":[{"areas":[{"codigo":"AREA","corte":"1000.0000","peso":"12.5000","rotulo":"Área"}],"baseLegal":"Base","grupoAreaEnem":{"codigo":"GRUPO","rotulo":"Grupo"}}]}""", "ddea8613477a37f3cf7ba158d144dfcfbd4c0cd019fe36861f1da2f662d542d2")]
    [InlineData("1.5000", "999.9990", """{"quadroPesoAreaEnem":[{"areas":[{"codigo":"AREA","corte":"999.9990","peso":"1.5000","rotulo":"Área"}],"baseLegal":"Base","grupoAreaEnem":{"codigo":"GRUPO","rotulo":"Grupo"}}]}""", "05e51e7e0a8e3151c175ea0ff5093164b009118cff885a2302584e99e0cda87c")]
    public void LerEEscrever_ValoresPublicados_PreservaBytesEHash(string peso, string corte, string textoEsperado, string hashEsperado)
    {
        JsonObject bloco = Bloco(peso, corte);
        LeitorEnvelope leitor = new();
        IReadOnlyList<GrupoPesoAreaEnemCongelado>? grupos = LeituraDaClassificacao.LerQuadroPesoAreaEnem(leitor, bloco);
        leitor.Falhou.Should().BeFalse();
        byte[] reescrito = PerfilCanonicoV1.Instancia.Serializar(new JsonObject { ["quadroPesoAreaEnem"] = AreasDoEnemNoDocumentoCongelado.QuadroDePesos(grupos!) });
        reescrito.Should().Equal(Encoding.UTF8.GetBytes(textoEsperado));
        PerfilCanonicoV1.Instancia.HashHex(reescrito).Should().Be(hashEsperado);
    }

    [Fact]
    public void Ler_PesoComQuatroCasasSignificativas_RecusaFormato()
    {
        LeitorEnvelope leitor = new();
        LeituraDaClassificacao.LerQuadroPesoAreaEnem(leitor, Bloco("1.2345", "1000.0000"));
        leitor.Falha<object>().Errors.Should().ContainSingle(e => e.Error.Code == CodigosDeValidacao.Formato);
    }

    private static JsonObject Bloco(string peso, string corte) => new()
    {
        ["quadroPesoAreaEnem"] = new JsonArray(new JsonObject
        {
            ["grupoAreaEnem"] = new JsonObject { ["codigo"] = "GRUPO", ["rotulo"] = "Grupo" },
            ["baseLegal"] = "Base",
            ["areas"] = new JsonArray(new JsonObject { ["codigo"] = "AREA", ["rotulo"] = "Área", ["peso"] = peso, ["corte"] = corte }),
        }),
    };
}
