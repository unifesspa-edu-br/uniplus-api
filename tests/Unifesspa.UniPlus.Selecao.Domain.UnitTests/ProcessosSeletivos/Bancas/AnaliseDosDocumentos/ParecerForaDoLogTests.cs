namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using static ParecerDeTeste;

public sealed class ParecerForaDoLogTests
{
    private const string Texto = "Explicação escrita por quem avalia";

    [Fact]
    public void ToString_DoQueCarregaTextoOuResposta_MostraSoONomeDoTipo()
    {
        ParecerInformado informado = TudoAceito() with { TextoDoAceite = Texto };
        ParecerConferido conferido = Conferir(informado).Value!;
        object[] carregam =
        [
            informado, informado.Itens[0], informado.Marcacoes[0],
            conferido, conferido.Itens[0], conferido.Marcacoes[0],
            TextoDoParecer.DaExplicacao(Texto),
        ];

        carregam.Select(static valor => $"{valor}").Should().Equal(carregam.Select(static valor => valor.GetType().Name));
    }
}
