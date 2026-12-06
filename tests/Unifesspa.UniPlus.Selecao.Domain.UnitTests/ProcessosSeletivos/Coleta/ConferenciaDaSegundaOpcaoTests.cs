namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

public sealed class ConferenciaDaSegundaOpcaoTests
{
    private const string Segunda = "MODALIDADE_SEGUNDA_OPCAO";
    private readonly FaseCronograma _fase = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);

    [Fact]
    public void Conferir_CampoDaModalidadeDependeDaSegundaOpcao_RecusaCiclo()
    {
        ConhecimentoDosDados conhecimento = Conhecimento([new("PCD", 1, null, [Segunda])]);
        ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Select(static r => r.Error.Code)
            .Should().Contain(GrafoFormularioErrorCodes.GrafoComCiclo);
    }

    [Fact]
    public void Conferir_ModalidadeDependeDaSegundaOpcao_RecusaCiclo()
    {
        ConhecimentoDosDados conhecimento = Conhecimento([new("PCD", 1, null, [])]);
        CatalogoDosDadosCitados catalogo = conhecimento.Catalogo with
        { DependenciasDosDerivados = new Dictionary<string, IReadOnlyCollection<string>> { [Segunda] = ["MODALIDADE"], ["MODALIDADE"] = [Segunda] } };
        ConferenciaDasRegrasDosFormularios.Conferir(conhecimento with { Catalogo = catalogo })
            .Select(static r => r.Error.Code).Should().Contain(GrafoFormularioErrorCodes.GrafoComCiclo);
    }

    [Fact]
    public void Conferir_CitacaoAntesDaPerguntaDaModalidade_RecusaDadoPosterior()
    {
        ConhecimentoDosDados conhecimento = Conhecimento([new("OUTRO", 1, null, [Segunda]), new("PCD", 2, null, [])]);
        ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Select(static r => r.Error.Code)
            .Should().Contain(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact]
    public void Conferir_CitacaoDepoisDaPerguntaDaModalidade_Aceita()
    {
        ConhecimentoDosDados conhecimento = Conhecimento([new("PCD", 1, null, []), new("OUTRO", 2, null, [Segunda])]);
        ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Should().BeEmpty();
    }

    private ConhecimentoDosDados Conhecimento(IReadOnlyList<ItemDoGrafo> itens)
    {
        FormularioDeclarado formulario = ColetaDeTeste.Obrigatorio("INSCRICAO", _fase);
        ColetaDoFormulario coleta = new ColetaDoFormulario(formulario, itens, [], [], []).ComAsRegrasDoGrafo();
        Dictionary<string, IReadOnlyCollection<string>> dependencias = new Dictionary<string, IReadOnlyCollection<string>> { [Segunda] = ["MODALIDADE"], ["MODALIDADE"] = ["PCD"] };
        CatalogoDosDadosCitados catalogo = new CatalogoDosDadosCitados(new Dictionary<string, string> { [Segunda] = "INSCRICAO", ["MODALIDADE"] = "INSCRICAO" }, [], dependencias);
        return new ConhecimentoDosDados([coleta], catalogo, [_fase]) { NumeroDeOpcoesDeCurso = 2 };
    }
}
