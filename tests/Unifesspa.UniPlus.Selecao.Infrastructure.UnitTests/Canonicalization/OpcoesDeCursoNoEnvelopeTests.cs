namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;

public sealed class OpcoesDeCursoNoEnvelopeTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SerializarELer_PreservaDeclaracao(bool indica)
    {
        ProcessoSeletivo processo = ExemploDeConfiguracao.Entrada().Processo;
        processo.DefinirOpcoesDeCurso(new(1, indica)).IsSuccess.Should().BeTrue();
        JsonObject envelope = new() { ["opcoesDeCurso"] = SerializacaoDasVagas.SerializarOpcoesDeCurso(processo) };
        LeitorEnvelope leitor = new();

        OpcoesDeCursoDoProcesso lida = LeituraDasOpcoesDeCurso.Ler(leitor, envelope);

        leitor.Falhou.Should().BeFalse();
        lida.IndicaCursoDaListaDeEspera.Should().Be(indica);
        lida.Numero.Should().Be(1);
    }

    [Fact]
    public void Ler_SemIndicacao_RecusaEnvelope()
    {
        JsonObject envelope = new() { ["opcoesDeCurso"] = new JsonObject { ["numero"] = 1 } };
        LeitorEnvelope leitor = new();

        LeituraDasOpcoesDeCurso.Ler(leitor, envelope);

        leitor.Falhou.Should().BeTrue();
    }
}
