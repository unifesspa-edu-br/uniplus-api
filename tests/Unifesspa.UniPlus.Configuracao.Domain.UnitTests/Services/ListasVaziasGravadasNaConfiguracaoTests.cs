namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class ListasVaziasGravadasNaConfiguracaoTests
{
    [Fact]
    public void Conferir_RegraDeModalidadeGravada_AceitaSomenteACondicaoGravada()
    {
        CatalogoDeDados catalogo = Catalogo(out _);
        PredicadoDnf gravado = Predicado(Operador.AlgumDe);
        ConferenciaDaRegraDeAplicabilidade.Conferir(gravado, gravado, catalogo).Should().BeEmpty();
        Recusa(ConferenciaDaRegraDeAplicabilidade.Conferir(Predicado(Operador.NenhumDe), gravado, catalogo), "regraDeAplicabilidade[0][0].valor");
        Recusa(ConferenciaDaRegraDeAplicabilidade.ConferirSemARegraVigente(gravado, catalogo), "regraDeAplicabilidade[0][0].valor");
    }

    [Fact]
    public void Conferir_OutroDadoComListaVazia_Recusa()
    {
        CatalogoDeDados catalogo = Catalogo(out _);
        Recusa(ConferenciaDaRegraDeAplicabilidade.Conferir(Predicado(Operador.AlgumDe, "OUTRO"), Predicado(Operador.AlgumDe), catalogo), "regraDeAplicabilidade[0][0].valor");
    }

    [Fact]
    public void ConferirRegrasPadrao_CondicaoNovaComListaVazia_Recusa()
    {
        CatalogoDeDados catalogo = Catalogo(out DadoCandidato derivado);
        Recusa(derivado.ConferirRegrasPadrao(Regras(Operador.AlgumDe), catalogo).Errors, "regras[0].quando[0][0].valor");
    }

    private static CatalogoDeDados Catalogo(out DadoCandidato derivado)
    {
        DadoCandidato opcao = DadoDeTesteDaAlteracao.Declarado("OPCAO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        opcao.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        derivado = DadoDeTesteDaAlteracao.Derivado("DERIVADO");
        DadoCandidato outro = DadoDeTesteDaAlteracao.Declarado("OUTRO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        outro.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        return new([opcao, outro, derivado], []);
    }

    private static IReadOnlyList<RegraPadraoLida> Regras(Operador operador) =>
        RegraPadraoLida.DasGravadas([RegraDerivacao.CriarBooleana(Predicado(operador))]);

    private static PredicadoDnf Predicado(Operador operador, string dado = "OPCAO") => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar(dado, operador, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!)]).Value!;

    private static void Recusa(IEnumerable<FieldError> erros, string campo) =>
        erros.Should().Contain(e => e.Field == campo && e.Error.Message == "Informe ao menos um valor.");
}
