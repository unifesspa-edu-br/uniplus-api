namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using static AvaliacaoEmVotacaoDeTeste;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao.VotacaoDaBancaErrorCodes;

public sealed class VotoInformadoTests
{
    private static IEnumerable<(string?, string)> Recusas(VotoInformado informado) =>
        informado.Recusas(Chaves).Select(static recusa => (recusa.Field, recusa.Error.Code));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("TALVEZ")]
    public void Recusas_SemSentidoValido_RecusaNoCampoDoSentido(string? sentido) =>
        Recusas(Informado(sentido)).Should().Equal(("sentido", Codigos.SentidoInvalido));

    [Theory]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    public void Recusas_Observacao_VaiAteOLimiteSemContarOsEspacosDasPontas(int caracteres, bool aceita)
    {
        IEnumerable<(string?, string)> recusas = Recusas(Informado(observacao: $" {new string('a', caracteres)} "));

        recusas.Should().Equal(aceita ? [] : [("observacao", CodigosDeValidacao.Tamanho)]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Recusas_SemObservacao_RecusaComoCampoObrigatorio(string? observacao) =>
        Recusas(Informado(observacao: observacao)).Should().Equal(("observacao", CodigosDeValidacao.Obrigatorio));

    [Fact]
    public void Recusas_ObservacaoComCaractereInvisivel_RecusaOFormato() =>
        Recusas(Informado(observacao: "antes\0depois")).Should().Equal(("observacao", CodigosDeValidacao.Formato));

    [Fact]
    public void Recusas_ItemSemResposta_RecusaAsMarcacoes() =>
        Recusas(Informado() with { Marcacoes = [new("assinatura", "ATENDIDO")] })
            .Should().Equal(("marcacoes", ConferenciaDaBancaErrors.ItemSemMarcacao().Code));

    [Fact]
    public void Recusas_SemOsItensDeConferencia_NaoConfereAsMarcacoes() =>
        CodigosDe((Informado(null) with { Marcacoes = [] }).Recusas(chavesDeConferencia: null))
            .Should().Equal(Codigos.SentidoInvalido);

    [Fact]
    public void EmClaro_GuardaAsMarcacoesNaOrdemDaListaEAObservacaoAparada()
    {
        VotoInformado informado = Informado("DESFAVORAVEL", "  falta a assinatura  ") with
        {
            Marcacoes = [new("assinatura", "NAO_ATENDIDO"), new("documento_legivel", "ATENDIDO")],
        };

        VotoEmClaro voto = informado.EmClaro(Chaves);

        (voto.Conteudo.Sentido, voto.Conteudo.Observacao).Should().Be((SentidoDoMotivo.Desfavoravel, "falta a assinatura"));
        voto.Marcacoes.RegistroId.Should().Be(voto.Conteudo.VotoId);
        voto.Marcacoes.Marcacoes.Select(static marcacao => (marcacao.Chave, marcacao.Resposta)).Should().Equal(
            ("documento_legivel", RespostaDaConferencia.Atendido), ("assinatura", RespostaDaConferencia.NaoAtendido));
    }

    [Fact]
    public void EmClaro_DeVotoRecusado_Lanca() =>
        FluentActions.Invoking(() => Informado(null).EmClaro(Chaves)).Should().Throw<InvalidOperationException>();

    [Fact]
    public void ToString_DosTiposComVoto_NaoMostraOVoto()
    {
        VotoInformado informado = Informado(observacao: "reservada");
        VotoEmClaro emClaro = informado.EmClaro(Chaves);

        object[] comVoto = [informado, emClaro, emClaro.Conteudo, Preparado(emClaro), Pedido(informado)];

        comVoto.Select(static valor => valor.ToString()).Should().Equal(comVoto.Select(static valor => valor.GetType().Name));
    }
}
