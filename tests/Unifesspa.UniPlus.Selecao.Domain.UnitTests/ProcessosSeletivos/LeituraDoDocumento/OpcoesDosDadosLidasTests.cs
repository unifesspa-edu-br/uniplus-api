namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class OpcoesDosDadosLidasTests
{
    [Fact]
    public void Ler_OpcoesNaColeta_PreservaOrdemEQuantidades()
    {
        DeclaracoesDoDocumento documento = new(Identificacao(), Fases())
        {
            OpcoesDosDados = [new(0, Escolaridade, [new(0, "B", "Segundo"), new(1, "A", "Primeiro")], 1, 2)],
        };
        ColetaLida lida = Ler(documento, CadastrosDaColeta());
        OpcoesDoDado dado = lida.Coleta.OpcoesDosDados.Should().ContainSingle().Subject;
        dado.Opcoes.Select(static opcao => opcao.Codigo).Should().Equal("B", "A");
        dado.QuantidadeMinimaDeEscolhas.Should().Be(1);
        dado.QuantidadeMaximaDeEscolhas.Should().Be(2);
        Causas(lida).Should().BeEmpty();
    }
}
