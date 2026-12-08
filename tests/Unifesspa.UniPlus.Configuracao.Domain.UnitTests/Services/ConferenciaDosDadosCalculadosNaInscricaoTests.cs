namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.ConteudosDoModeloDeTeste;
using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

public sealed class ConferenciaDosDadosCalculadosNaInscricaoTests
{
    private static readonly DadosCalculadosDoCatalogo Calculados = DadosCalculadosDoCatalogo.De([
        new DadoCalculadoDoCatalogo("MODALIDADE_CONVOCACAO", "Modalidade da convocação", "RESULTADO_FINAL", []),
        new DadoCalculadoDoCatalogo("MODALIDADE", "Modalidade", "INSCRICAO", []),
        new DadoCalculadoDoCatalogo("DERIVADO", "Dado derivado", "INSCRICAO", ["MODALIDADE_CONVOCACAO"]),
    ]);

    private static ConteudoDoModelo Conteudo() => new("Inscrição", [Pagina(), new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null)], [Item("CAMPO")], [], [], []);
    private static List<FieldError> Conferir(ConteudoDoModelo conteudo, DeclaracaoDoFormulario declaracao, bool inteiro = true) =>
        ConferenciaDoConteudoDoModelo.Conferir(declaracao, conteudo, Calculados, (LeituraDoConteudoDoModelo.Inteira(conteudo) with { PorInteiro = inteiro }), new HashSet<string>(StringComparer.Ordinal));

    [Theory]
    [InlineData("item")]
    [InlineData("pagina")]
    [InlineData("termo")]
    [InlineData("documento")]
    public void Inscricao_CitaDadoPosterior_RecusaNoConteudo(string parte)
    {
        ConteudoDoModelo conteudo = ComCitacao(parte);
        FieldError erro = Conferir(conteudo, DaInscricao).Single(e => e.Error.Code == ModeloFormularioErrorCodes.DadoConhecidoDepoisDaInscricao);
        erro.Field.Should().Be("conteudo");
        erro.Origem.Should().Be("MODALIDADE_CONVOCACAO");
        erro.Error.Message.Should().Be("O dado 'Modalidade da convocação' só fica conhecido depois da inscrição e não pode ser citado em regra do modelo de inscrição.");
    }

    private static ConteudoDoModelo ComCitacao(string parte)
    {
        ConteudoDoModelo conteudo = Conteudo();
        PredicadoDnf predicado = Quando("MODALIDADE_CONVOCACAO");
        return parte switch
        {
            "item" => conteudo with { Itens = [Item("CAMPO", 0, predicado)] },
            "pagina" => conteudo with { Paginas = [Pagina(exibicao: predicado), conteudo.Paginas[1]] },
            "termo" => conteudo with { Termos = [Termo("TERMO", 0, predicado)] },
            _ => conteudo with { ConjuntoDeDocumentos = Conjunto(Documento("RG", predicado)) },
        };
    }

    [Fact]
    public void Inscricao_CitacoesRepetidasEOutroDado_RecusaUmaVezNaOrdem()
    {
        ConteudoDoModelo conteudo = Conteudo() with
        {
            Itens = [Item("CAMPO", 0, Quando("DERIVADO"))],
            Termos = [Termo("TERMO", 0, Quando("MODALIDADE_CONVOCACAO")), Termo("OUTRO", 1, Quando("DERIVADO"))],
        };
        Conferir(conteudo, DaInscricao).Where(e => e.Error.Code == ModeloFormularioErrorCodes.DadoConhecidoDepoisDaInscricao)
            .Select(e => e.Origem).Should().Equal("DERIVADO", "MODALIDADE_CONVOCACAO");
    }

    [Fact]
    public void Inscricao_ComDadoPosteriorEEstruturaInvalida_AcumulaRecusas()
    {
        ConteudoDoModelo conteudo = Conteudo() with { Itens = [Item("CAMPO", 0, Quando("MODALIDADE_CONVOCACAO")) with { PaginaCodigo = null }] };
        List<FieldError> erros = Conferir(conteudo, DaInscricao);
        erros[0].Error.Code.Should().Be(ModeloFormularioErrorCodes.DadoConhecidoDepoisDaInscricao);
        erros.Should().Contain(e => e.Error.Code == EstruturaFormularioErrorCodes.ItemForaDeSecao);
    }

    [Fact]
    public void Inscricao_ComDadoPosteriorEGrafoInvalido_AcumulaRecusas()
    {
        ConteudoDoModelo conteudo = Conteudo() with { Itens = [Item("CAMPO", 0, Quando("DERIVADO")), Item("OUTRO", 1, Quando("DESCONHECIDO"))] };
        List<FieldError> erros = Conferir(conteudo, DaInscricao);
        erros[0].Error.Code.Should().Be(ModeloFormularioErrorCodes.DadoConhecidoDepoisDaInscricao);
        erros.Should().Contain(e => e.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void Inscricao_CitaDadoConhecido_Aceita() =>
        Conferir(Conteudo() with { Itens = [Item("CAMPO", 0, Quando("MODALIDADE"))] }, DaInscricao).Should().BeEmpty();

    [Fact]
    public void Inscricao_CitaDadoComDependenciaPosterior_Recusa() =>
        Conferir(Conteudo() with { Itens = [Item("CAMPO", 0, Quando("DERIVADO"))] }, DaInscricao)
            .Should().Contain(e => e.Error.Code == ModeloFormularioErrorCodes.DadoConhecidoDepoisDaInscricao && e.Origem == "DERIVADO");

    [Fact]
    public void Habilitacao_CitaDadoPosterior_Aceita() =>
        Conferir(Conteudo() with { Itens = [Item("CAMPO", 0, Quando("MODALIDADE_CONVOCACAO"))] }, DeOutraFaseObrigatoria).Should().BeEmpty();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Inscricao_ComErroDeFormaOuParteNaoLida_AcumulaRecusa(bool inteiro)
    {
        ConteudoDoModelo conteudo = Conteudo() with { Itens = [Item("CAMPO", -1, Quando("MODALIDADE_CONVOCACAO"))] };
        List<FieldError> erros = Conferir(conteudo, DaInscricao, inteiro);
        erros.Should().Contain(e => e.Error.Code == ModeloFormularioErrorCodes.DadoConhecidoDepoisDaInscricao);
        erros.Count.Should().BeGreaterThan(1);
        erros[^1].Error.Code.Should().Be(ModeloFormularioErrorCodes.DadoConhecidoDepoisDaInscricao);
    }
}
