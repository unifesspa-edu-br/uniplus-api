namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;
using AwesomeAssertions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class OpcoesDosDadosNoEnvelopeTests
{
    [Fact]
    public void SerializarELer_OpcoesEQuantidades_PreservaConteudoEHash()
    {
        ColetaDeclarada coleta = ColetaDeclarada.ComOpcoesDosDados([new OpcoesDoDado("DADO", [Opcao("B", 0), Opcao("A", 1)], 1, 2)], [], [], [], [], [], null);
        JsonObject original = new() { ["opcoesDosDados"] = OpcoesDosDadosNoEnvelope.Serializar(coleta.OpcoesDosDados) };
        LeitorEnvelope leitor = new();
        IReadOnlyList<OpcoesDoDado> lidas = OpcoesDosDadosNoEnvelope.Ler(leitor, original);
        leitor.Falhou.Should().BeFalse();
        lidas.Single().QuantidadeMinimaDeEscolhas.Should().Be(1);
        lidas.Single().QuantidadeMaximaDeEscolhas.Should().Be(2);
        lidas.Single().Opcoes.Select(static opcao => opcao.Codigo).Should().Equal("B", "A");
        JsonObject refeito = new() { ["opcoesDosDados"] = OpcoesDosDadosNoEnvelope.Serializar(lidas) };
        PerfilCanonicoV1 perfil = PerfilCanonicoV1.Instancia;
        perfil.HashHex(perfil.Serializar(refeito)).Should().Be(perfil.HashHex(perfil.Serializar(original)));
    }

    private static OpcaoDeclaradaFato Opcao(string codigo, int ordem) => OpcaoDeclaradaFato.Criar("DADO", codigo, codigo, ordem).Value!;
}
