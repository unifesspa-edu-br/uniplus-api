namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ReservaDeVagasDeTeste;

/// <summary>Os dados que as condições citam: os da inscrição enviada junto com os informados por quem avalia, que não vêm das respostas.</summary>
public sealed class DadosDasCondicoesNaVersaoFixadaTests
{
    private const string ModalidadeDaConvocacao = "MODALIDADE_CONVOCACAO";

    private static readonly PredicadoDnf ConvocadoPorLbPpiQueConcorreComoPpi = Condicao(
        (ModalidadeDaConvocacao, JsonSerializer.SerializeToElement("LB_PPI")), ("CONCORRER_PPI", JsonSerializer.SerializeToElement(true)));

    [Theory(DisplayName = "O dado informado decide a condição junto com a resposta da inscrição")]
    [InlineData("LB_PPI", true, Ternario.Verdadeiro)]
    [InlineData("AC", true, Ternario.Falso)]
    [InlineData("LB_PPI", false, Ternario.Falso)]
    public void DadoInformado_DecideJuntoComAResposta(string modalidade, bool ppi, Ternario esperado) =>
        Avaliar(ppi, new() { [ModalidadeDaConvocacao] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(modalidade)) }).Should().Be(esperado);

    [Fact(DisplayName = "Sem o dado informado, a condição que o cita fica indeterminada")]
    public void DadoNaoInformado_Indeterminado() => Avaliar(ppi: true, []).Should().Be(Ternario.Indeterminado);

    [Fact(DisplayName = "Das condições, só se leem as respostas da inscrição: o dado informado não é pedido")]
    public void Pedidas_NaoTrazemODadoInformado() =>
        new DadosDasCondicoesNaVersaoFixada(Contexto(), [ConvocadoPorLbPpiQueConcorreComoPpi]).Pedidas.Dados.Should().BeEquivalentTo(["CONCORRER_PPI"]);

    [Fact(DisplayName = "O dado citado por mais de uma condição aparece uma vez só")]
    public void DadosCitados_SemRepeticao() =>
        DadosDasCondicoesNaVersaoFixada.DadosCitados([ConvocadoPorLbPpiQueConcorreComoPpi, ConvocadoPorLbPpiQueConcorreComoPpi])
            .Should().Equal(ModalidadeDaConvocacao, "CONCORRER_PPI");

    private static Ternario Avaliar(bool ppi, Dictionary<string, DadoResolvido> informados) =>
        ConvocadoPorLbPpiQueConcorreComoPpi.Avaliar(new DadosDasCondicoesNaVersaoFixada(Contexto(), [ConvocadoPorLbPpiQueConcorreComoPpi])
            .Resolver(Lida(ppi), envio: null, datas: [], informados).Dados);

    private static PredicadoDnf Condicao(params (string Dado, JsonElement Valor)[] condicoes) => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [.. condicoes.Select(static condicao => (0, CondicaoDnf.Criar(condicao.Dado, Operador.Igual, condicao.Valor).Value!))]).Value!;

    private static ContextoDaVersaoFixada Contexto()
    {
        ConfiguracaoAvaliavel configuracao = Configuracao(derivaModalidade: true);
        RespostasAdmitidas admitidas = new(new Dictionary<string, DefinicaoDaResposta>(), new HashSet<string>(), new Dictionary<string, IReadOnlySet<string>>(),
            new HashSet<Guid>(), new Dictionary<TermoNoFormulario, TermoAdmitido>(), FormulariosDasRespostas.Vazio);
        return new([], new Dictionary<string, IReadOnlySet<string>>(), admitidas, configuracao, configuracao, null, []);
    }

    private static RespostasLidasParaOEnquadramento Lida(bool ppi) => new(Guid.CreateVersion7(), 1, FormularioDaInscricao.Reidratar(Guid.CreateVersion7(),
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            Respostas(OrigemEscolar.SomentePublica, pcd: false, ep: true, ppi: ppi, q: false, renda: true), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio, null));
}
