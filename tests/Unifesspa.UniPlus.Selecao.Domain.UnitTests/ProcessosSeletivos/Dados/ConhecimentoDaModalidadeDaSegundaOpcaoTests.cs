namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

public sealed class ConhecimentoDaModalidadeDaSegundaOpcaoTests
{
    [Theory]
    [InlineData(1, ConhecimentoDoDadoNoPonto.ForaDoProcesso)]
    [InlineData(2, ConhecimentoDoDadoNoPonto.Conhecido)]
    public void NoPonto_NumeroDeOpcoes_ConsideraSeOProcessoCalcula(int numero, ConhecimentoDoDadoNoPonto esperado)
    {
        FaseCronograma fase = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        FormularioDeclarado formulario = ColetaDeTeste.Obrigatorio("INSCRICAO", fase);
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string>(), [],
            new Dictionary<string, IReadOnlyCollection<string>> { ["MODALIDADE_SEGUNDA_OPCAO"] = ["MODALIDADE"], ["MODALIDADE"] = ["CAMPO"] });
        ConhecimentoDosDados conhecimento = new([ColetaDeTeste.Coleta(formulario, "CAMPO")], catalogo, [fase]) { NumeroDeOpcoesDeCurso = numero };
        conhecimento.NoPonto("MODALIDADE_SEGUNDA_OPCAO", new PontoDeUso(fase, formulario)).Should().Be(esperado);
    }
}
