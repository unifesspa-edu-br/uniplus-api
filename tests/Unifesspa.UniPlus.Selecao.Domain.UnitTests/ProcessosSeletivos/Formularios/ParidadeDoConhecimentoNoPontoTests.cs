namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

public sealed class ParidadeDoConhecimentoNoPontoTests
{
    [Theory]
    [InlineData("derivado", ConhecimentoDoDadoNoPonto.Conhecido)]
    [InlineData("facultativo", ConhecimentoDoDadoNoPonto.RespostaNaoAlcancada)]
    [InlineData("ausente", ConhecimentoDoDadoNoPonto.ForaDoProcesso)]
    [InlineData("posterior", ConhecimentoDoDadoNoPonto.ConhecidoEmFasePosterior)]
    [InlineData("fora_do_cronograma", ConhecimentoDoDadoNoPonto.FaseDoCatalogoForaDoCronograma)]
    [InlineData("incompleto", ConhecimentoDoDadoNoPonto.DependenciaDesconhecida)]
    public void NoPonto_ConformeOrigemFaseEDependencias_MantemResultado(string dado, ConhecimentoDoDadoNoPonto esperado)
    {
        (ConhecimentoDosDados conhecimento, PontoDeUso ponto) = Cenario();
        conhecimento.NoPonto(dado, ponto).Should().Be(esperado);
    }

    [Fact]
    public void NaExigencia_ComDependenciaDerivadaAlcancada_ConheceODado()
    {
        (ConhecimentoDosDados conhecimento, PontoDeUso ponto) = Cenario();
        ConhecimentoNaExigencia resultado = conhecimento.NaExigencia("derivado_aninhado", ponto);
        resultado.Situacao.Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
        resultado.RecusaDaFase.Should().BeNull();
    }

    private static (ConhecimentoDosDados, PontoDeUso) Cenario()
    {
        FaseCronograma anterior = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        FaseCronograma atual = FaseDeTeste.Criar(2, "HABILITACAO");
        FaseCronograma posterior = FaseDeTeste.Criar(3, "RESULTADO");
        FormularioDeclarado produtor = ColetaDeTeste.Obrigatorio("INSCRICAO", anterior);
        FormularioDeclarado facultativo = ColetaDeTeste.Facultativo("OPCIONAL", anterior);
        FormularioDeclarado destino = ColetaDeTeste.Obrigatorio("HABILITACAO", atual);
        CatalogoDosDadosCitados catalogo = new(
            new Dictionary<string, string> { ["posterior"] = "RESULTADO", ["fora_do_cronograma"] = "INEXISTENTE" }, [],
            new Dictionary<string, IReadOnlyCollection<string>> { ["derivado"] = ["resposta"], ["derivado_aninhado"] = ["derivado"], ["incompleto"] = ["ausente"] });
        ConhecimentoDosDados conhecimento = new([ColetaDeTeste.Coleta(produtor, "resposta"), ColetaDeTeste.Coleta(facultativo, "facultativo"),
            ColetaDeTeste.Coleta(destino, "proprio")], catalogo, [anterior, atual, posterior]);
        return (conhecimento, new PontoDeUso(atual, destino));
    }
}
