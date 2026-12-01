namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;

public sealed class IdentificadoresDasRegrasDosFormulariosAoCongelarTests
{
    [Fact]
    public async Task Publicar_RegraCitaIntegracao_IdentificaFormulario()
    {
        ApoioDosIdentificadoresDoFormulario apoio = new(OperacaoQueCongela.Publicar);
        apoio.TornarDadoCitadoIntegracao();
        Result resultado = await apoio.CongelarAsync();
        resultado.Errors.Should().Contain(causa => causa.Error.Code == GrafoFormularioErrorCodes.CitaDadoDeIntegracao
            && causa.Field == $"/formularios/0/itens/{apoio.IndiceDoItem(DadoCitadoDeTeste.Dado)}/exibicao/0/0/codigoDoDado" && causa.Identificadores != null
            && causa.Identificadores.Single() == new IdentificadorDoItem("formularios", "INSCRICAO"));
    }

    [Fact]
    public async Task Publicar_OrigemDosValoresAusente_IdentificaFormulario()
    {
        ApoioDosIdentificadoresDoFormulario apoio = new(OperacaoQueCongela.Publicar);
        apoio.RetirarValoresDoCatalogo();
        Result resultado = await apoio.CongelarAsync();
        resultado.Errors.Should().Contain(causa => causa.Error.Code == "ProcessoSeletivo.DadoDeSelecaoSemOrigemDeValores"
            && causa.Field == $"/formularios/0/itens/{apoio.IndiceDoItem("COR_RACA")}/codigoDoDado" && causa.Identificadores != null
            && causa.Identificadores.Single() == new IdentificadorDoItem("formularios", "INSCRICAO"));
    }
}
