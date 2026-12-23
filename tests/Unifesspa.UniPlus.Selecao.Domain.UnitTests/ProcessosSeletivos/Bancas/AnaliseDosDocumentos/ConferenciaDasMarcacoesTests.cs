namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ParecerDeTeste;

public sealed class ConferenciaDasMarcacoesTests
{
    private static readonly MarcacaoInformada[] Validas = [new(ArquivoLegivel, "ATENDIDO"), new(DocumentoAssinado, "NAO_SE_APLICA")];

    [Fact]
    public void Conferir_ItemQueNaoValeParaOCadastro_RecusaComOIdentificador()
    {
        FieldError recusa = Marcar([.. Validas, new("laudo_presente", "ATENDIDO")]).Errors.Should().ContainSingle().Subject;

        (recusa.Field, recusa.Error.Code).Should().Be(("marcacoes[2].chave", ConferenciaDaBancaErrorCodes.MarcacaoNaoSeAplica));
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("marcacoes", "laudo_presente"));
    }

    [Fact]
    public void Conferir_ChaveSemFormaDeChave_NaoDevolveOTextoRecebido()
    {
        FieldError recusa = Marcar([.. Validas, new("Texto digitado por engano", "ATENDIDO")]).Errors.Should().ContainSingle().Subject;

        recusa.Error.Code.Should().Be(ConferenciaDaBancaErrorCodes.MarcacaoNaoSeAplica);
        recusa.Identificadores.Should().BeNull();
    }

    [Fact]
    public void Conferir_MarcacaoSemChave_ExigeOItem() =>
        Recusas(Marcar([.. Validas, new(null, "ATENDIDO")])).Should().Equal(("marcacoes[2].chave", CodigosDeValidacao.Obrigatorio));

    [Fact]
    public void Conferir_MesmoItemMarcadoDuasVezes_RecusaASegundaMarcacao() =>
        Recusas(Marcar([.. Validas, new(ArquivoLegivel, "NAO_ATENDIDO")]))
            .Should().Equal(("marcacoes[2].chave", ConferenciaDaBancaErrorCodes.MarcacaoRepetida));

    [Theory]
    [InlineData(null, CodigosDeValidacao.Obrigatorio)]
    [InlineData(" ", CodigosDeValidacao.Obrigatorio)]
    [InlineData("SIM", ConferenciaDaBancaErrorCodes.RespostaInvalida)]
    public void Conferir_RespostaAusenteOuDesconhecida_Recusa(string? resposta, string codigo) =>
        Recusas(Marcar([new(ArquivoLegivel, resposta), Validas[1]])).Should().Equal(("marcacoes[0].resposta", codigo));

    [Fact]
    public void Conferir_ItensSemMarcacao_RecusaCadaUmComOIdentificador()
    {
        Result<ParecerConferido> resultado = Marcar([]);

        Recusas(resultado).Should().Equal(
            ("marcacoes", ConferenciaDaBancaErrorCodes.ItemSemMarcacao), ("marcacoes", ConferenciaDaBancaErrorCodes.ItemSemMarcacao));
        resultado.Errors.SelectMany(static recusa => recusa.Identificadores!).Select(static item => item.Identificador)
            .Should().Equal(ArquivoLegivel, DocumentoAssinado);
    }

    [Fact]
    public void Conferir_BancaSemListaDeConferencia_AceitaSemMarcacoes() =>
        ParecerConferido.Conferir(TudoAceito() with { Marcacoes = [] }, Analise, [], Motivos, []).IsSuccess.Should().BeTrue();

    [Theory]
    [InlineData(ConteudoCifradoDasMarcacoes.MaximoDeRespostas, true)]
    [InlineData(ConteudoCifradoDasMarcacoes.MaximoDeRespostas + 1, false)]
    public void Conferir_ListaPublicadaAcimaDoQueCabeNoParecer_RecusaEmVezDeFalharNaGravacao(int quantidade, bool aceito)
    {
        string[] chaves = [.. Enumerable.Range(1, quantidade).Select(static numero => $"item_{numero}")];
        ParecerInformado parecer = TudoAceito() with { Marcacoes = [.. chaves.Select(static chave => new MarcacaoInformada(chave, "ATENDIDO"))] };

        Result<ParecerConferido> resultado = ParecerConferido.Conferir(parecer, Analise, [], Motivos, chaves);

        resultado.IsSuccess.Should().Be(aceito);
        resultado.Errors.Select(static recusa => recusa.Error.Code)
            .Should().Equal(aceito ? [] : [ConferenciaDaBancaErrorCodes.ListaAcimaDoLimite]);
    }

    private static Result<ParecerConferido> Marcar(MarcacaoInformada[] marcacoes) => Conferir(TudoAceito() with { Marcacoes = marcacoes });
}
