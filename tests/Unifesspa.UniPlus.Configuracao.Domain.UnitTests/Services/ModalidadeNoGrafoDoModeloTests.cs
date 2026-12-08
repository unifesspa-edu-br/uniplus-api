namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.ConteudosDoModeloDeTeste;
using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

public sealed class ModalidadeNoGrafoDoModeloTests
{
    private static readonly DadosCalculadosDoCatalogo Calculados = DadosCalculadosDoCatalogo.De(
        new[] { "MODALIDADE", "MODALIDADE_SEGUNDA_OPCAO", "MODALIDADE_CONVOCACAO", "RENDA_PER_CAPITA" }
            .Select(static codigo => new DadoCalculadoDoCatalogo(codigo, codigo, "INSCRICAO", [])));

    private static PredicadoDnf Condicao(string dado) => Quando(dado, Operador.Igual, JsonSerializer.SerializeToElement("AC_PCD"));

    private static ConteudoDoModelo Conteudo(ItemDoModelo item) => new(
        "Inscrição", [Pagina(), new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null)],
        [item], [], [], []);

    private static List<FieldError> Conferir(ConteudoDoModelo conteudo) =>
        ConferenciaDoConteudoDoModelo.Conferir(DaInscricao, conteudo, Calculados, leitura: LeituraDoConteudoDoModelo.Inteira(conteudo), dadosRecusadosPeloCatalogo: new HashSet<string>(StringComparer.Ordinal));

    [Fact]
    public void Item_CitaModalidadeSemRegraPadrao_Aceita() =>
        Conferir(Conteudo(Item("CERTIFICADO", exibicao: Condicao(ModalidadeDoCandidato.Dado)))).Should().BeEmpty();

    [Fact]
    public void Pagina_CitaModalidadeSemRegraPadrao_Aceita() =>
        Conferir(Conteudo(Item("CERTIFICADO")) with
        {
            Paginas = [Pagina(exibicao: Condicao(ModalidadeDoCandidato.Dado)), new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null)],
        }).Should().BeEmpty();

    [Fact]
    public void Termo_CitaModalidadeSemRegraPadrao_Aceita() =>
        Conferir(Conteudo(Item("CERTIFICADO")) with { Termos = [Termo("CIENCIA", 0, Condicao(ModalidadeDoCandidato.Dado))] }).Should().BeEmpty();

    [Fact]
    public void Documento_CitaModalidadeSemRegraPadrao_Aceita() =>
        Conferir(Conteudo(Item("CERTIFICADO")) with
        {
            ConjuntoDeDocumentos = Conjunto(Documento("LAUDO", Condicao(ModalidadeDoCandidato.Dado))),
        }).Should().BeEmpty();

    [Theory]
    [InlineData("MODALIDADE_SEGUNDA_OPCAO")]
    [InlineData("MODALIDADE_CONVOCACAO")]
    [InlineData("RENDA_PER_CAPITA")]
    public void Item_CitaDadoCalculadoSemDependencias_Aceita(string dado) =>
        Conferir(Conteudo(Item("CERTIFICADO", exibicao: Condicao(dado))))
            .Should().BeEmpty();
    [Fact]
    public void Item_CitaDadoNaoCalculado_RecusaComoDesconhecido() =>
        Conferir(Conteudo(Item("CERTIFICADO", exibicao: Condicao("OUTRO_CALCULADO"))))
            .Should().ContainSingle().Which.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);

}
