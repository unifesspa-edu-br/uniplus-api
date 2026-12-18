namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class ListasVaziasJaGravadasTests
{
    private static readonly Dictionary<string, DescritorDadoCandidato> Vocabulario = new(StringComparer.Ordinal)
    {
        ["COR"] = DescritorDadoCandidato.Criar("COR", TipoDominioDado.CategoricoEstatico, ["AZUL"]).Value!,
        ["OUTRO"] = DescritorDadoCandidato.Criar("OUTRO", TipoDominioDado.CategoricoEstatico, ["AZUL"]).Value!,
        ["MODALIDADE"] = DescritorDadoCandidato.Criar("MODALIDADE", TipoDominioDado.CategoricoDinamico, null).Value!,
    };

    [Theory]
    [InlineData(Operador.AlgumDe)]
    [InlineData(Operador.NenhumDe)]
    public void ConferirCondicoes_ListaNova_RecusaComDetalhes(Operador operador)
    {
        PredicadoDnf predicado = Predicado(Condicao("COR", operador));
        RecusaDaCondicao recusa = PredicadoDnfValidador.ConferirCondicoes(predicado, Vocabulario).Should().ContainSingle().Which;
        ConferirRecusa(recusa, "COR=[]");
        PredicadoDnfValidador.Validar(predicado, Vocabulario).Errors.Should().ContainSingle().Which.Field.Should().Be("[0][0].valor");
    }

    [Theory]
    [InlineData(Operador.AlgumDe)]
    [InlineData(Operador.NenhumDe)]
    public void ConferirCondicoes_TodasGravadas_AceitaListaVazia(Operador operador)
    {
        PredicadoDnf predicado = Predicado(Condicao("COR", operador));
        PredicadoDnfValidador.ConferirCondicoes(predicado, Vocabulario, listasVaziasJaGravadas: ListasVaziasJaGravadas.Todas).Should().BeEmpty();
        PredicadoDnfValidador.Validar(predicado, Vocabulario, listasVaziasJaGravadas: ListasVaziasJaGravadas.Todas).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(Operador.AlgumDe)]
    [InlineData(Operador.NenhumDe)]
    public void ConferirCondicoes_MesmoDadoEOperadorGravados_AceitaListaVazia(Operador operador)
    {
        CondicaoDnf condicao = Condicao("COR", operador);
        ListasVaziasJaGravadas gravadas = ListasVaziasJaGravadas.De([condicao]);
        PredicadoDnfValidador.ConferirCondicoes(Predicado(condicao), Vocabulario, listasVaziasJaGravadas: gravadas).Should().BeEmpty();
    }

    [Theory]
    [InlineData("OUTRO", Operador.AlgumDe, "[]")]
    [InlineData("COR", Operador.NenhumDe, "[]")]
    [InlineData("COR", Operador.AlgumDe, "[\"AZUL\"]")]
    public void ConferirCondicoes_GravadaDiferente_RecusaListaVazia(string dado, Operador operador, string valor)
    {
        ListasVaziasJaGravadas gravadas = ListasVaziasJaGravadas.De([Condicao(dado, operador, valor)]);
        RecusaDaCondicao recusa = PredicadoDnfValidador.ConferirCondicoes(Predicado(Condicao("COR", Operador.AlgumDe)),
            Vocabulario, listasVaziasJaGravadas: gravadas).Should().ContainSingle().Which;
        ConferirRecusa(recusa, "COR=[]");
    }

    [Fact]
    public void ConferirCondicoes_RecusasEmCondicoesDistintas_PreservaOrdem()
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(2, Condicao("DESCONHECIDO", Operador.AlgumDe)),
            (2, Condicao("COR", Operador.AlgumDe)), (5, Condicao("OUTRO", Operador.NenhumDe))]).Value!;
        IReadOnlyList<RecusaDaCondicao> recusas = PredicadoDnfValidador.ConferirCondicoes(predicado, Vocabulario);
        recusas.Select(r => r.NoPredicado.Field).Should().Equal("[0][0].dado", "[0][1].valor", "[1][0].valor");
        PredicadoDnfValidador.Validar(predicado, Vocabulario).Errors.Select(e => e.Field).Should().Equal(recusas.Select(r => r.NoPredicado.Field));
    }

    [Fact]
    public void ConferirCondicoes_DadoDesconhecidoEListaVazia_RecusaApenasDado()
    {
        PredicadoDnf predicado = Predicado(Condicao("DESCONHECIDO", Operador.AlgumDe));
        RecusaDaCondicao recusa = PredicadoDnfValidador.ConferirCondicoes(predicado, Vocabulario).Should().ContainSingle().Which;
        recusa.NaCondicao.Error.Code.Should().Be(PredicadoDnfErrorCodes.DadoDesconhecido);
        recusa.NaCondicao.Field.Should().Be(CondicaoDnf.CampoDado);
    }

    [Theory]
    [InlineData("COR", Operador.AlgumDe)]
    [InlineData("COR", Operador.NenhumDe)]
    [InlineData("MODALIDADE", Operador.AlgumDe)]
    [InlineData("MODALIDADE", Operador.NenhumDe)]
    public void ConferirCadastroEPartes_ListaVazia_Recusam(string dado, Operador operador)
    {
        CondicaoDnf condicao = Condicao(dado, operador);
        var entrada = new CondicaoPrecondicaoInput(dado, operador.Codigo(), condicao.Valor);
        ConferirRecusa(PredicadoDnfValidador.ConferirPartes(entrada, 0, 0, Vocabulario, cadastro: true)!, $"{dado}=[]");
        ConferirRecusa(PredicadoDnfValidador.ConferirCadastro(Predicado(condicao), Vocabulario).Should().ContainSingle().Which, $"{dado}=[]");
    }

    [Fact]
    public void ConferirPartes_CadastroPadrao_RecusaListaVazia()
    {
        var entrada = new CondicaoPrecondicaoInput("COR", Operador.AlgumDe.Codigo(), JsonSerializer.SerializeToElement(Array.Empty<string>()));
        ConferirRecusa(PredicadoDnfValidador.ConferirPartes(entrada, 0, 0, Vocabulario)!, "COR=[]");
    }

    private static void ConferirRecusa(RecusaDaCondicao recusa, string origem)
    {
        recusa.NaCondicao.Error.Code.Should().Be(PredicadoDnfErrorCodes.ValorIncompativelComTipo);
        recusa.NaCondicao.Error.Message.Should().Be("Informe ao menos um valor.");
        recusa.NaCondicao.Field.Should().Be(CondicaoDnf.CampoValor);
        recusa.NaCondicao.Origem.Should().Be(origem);
        recusa.TipoEsperado.Should().Be(TipoDeValorEsperado.ListaDeTextos);
    }

    private static CondicaoDnf Condicao(string dado, Operador operador, string valor = "[]")
    {
        using JsonDocument documento = JsonDocument.Parse(valor);
        return CondicaoDnf.Criar(dado, operador, documento.RootElement).Value!;
    }

    private static PredicadoDnf Predicado(CondicaoDnf condicao) => PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
}
