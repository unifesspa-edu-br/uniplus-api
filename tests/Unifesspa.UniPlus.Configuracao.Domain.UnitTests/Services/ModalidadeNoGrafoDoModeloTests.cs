namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.ConteudosDoModeloDeTeste;
using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

public sealed class ModalidadeNoGrafoDoModeloTests
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyCollection<string>> SemDerivacoes =
        new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal);

    private static PredicadoDnf Condicao(string dado) => Quando(dado, Operador.Igual, JsonSerializer.SerializeToElement("AC_PCD"));

    private static ConteudoDoModelo Conteudo(ItemDoModelo item) => new(
        "Inscrição", [Pagina(), new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null)],
        [item], [], [], []);

    private static List<FieldError> Conferir(ConteudoDoModelo conteudo) =>
        ConferenciaDoConteudoDoModelo.Conferir(DaInscricao, conteudo, SemDerivacoes, conteudoPorInteiro: true);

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
    [InlineData("OUTRO_CALCULADO")]
    [InlineData("MODALIDADE_SEGUNDA_OPCAO")]
    [InlineData("MODALIDADE_CONVOCACAO")]
    public void Item_CitaOutroDadoSemRegraPadrao_Recusa(string dado) =>
        Conferir(Conteudo(Item("CERTIFICADO", exibicao: Condicao(dado))))
            .Should().ContainSingle().Which.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
}
