namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class IdentificadoresDosFormulariosAoCongelarTests
{
    [Fact]
    public async Task Publicar_InscricaoEmResultadoImportado_IdentificaFormulario()
    {
        ApoioDosIdentificadoresDoFormulario apoio = new(OperacaoQueCongela.Publicar);
        Result resultado = await apoio.PublicarResultadoImportadoAsync();
        resultado.Errors.Should().Contain(causa => causa.Error.Code == FormularioProcessoErrorCodes.InscricaoEmResultadoImportado
            && causa.Field == "/formularios/0" && causa.Identificadores != null
            && causa.Identificadores.Single() == new IdentificadorDoItem("formularios", "INSCRICAO"));
    }

    [Fact]
    public async Task Publicar_RetiradaSemAmpla_IdentificaFormulario()
    {
        ApoioDosIdentificadoresDoFormulario apoio = new(OperacaoQueCongela.Publicar);
        apoio.DeclararRetiradaSemAmpla();
        Result resultado = await apoio.CongelarAsync();
        resultado.Errors.Should().Contain(causa => causa.Error.Code == "ConsequenciasDoDescumprimento.RetiraAModalidadeSemAmplaConcorrencia"
            && causa.Field == "/formularios/0/consequenciaDaFaltaDeEnvio" && causa.Identificadores != null
            && causa.Identificadores.Single() == new IdentificadorDoItem("formularios", "HABILITACAO"));
    }

    [Theory]
    [InlineData(true, FormularioProcessoErrorCodes.FormularioDaIsencaoObrigatorio)]
    [InlineData(false, FormularioProcessoErrorCodes.IsencaoSemTaxa)]
    public async Task Publicar_FormularioNaFaseDeIsencao_IdentificaFormulario(bool obrigatorio, string codigo)
    {
        ApoioDosIdentificadoresDoFormulario apoio = new(OperacaoQueCongela.Publicar);
        apoio.DeclararFormularioNaFaseDeIsencao(obrigatorio);
        Result resultado = await apoio.CongelarAsync();
        resultado.Errors.Should().Contain(causa => causa.Error.Code == codigo && causa.Field == "/formularios/1"
            && causa.Identificadores != null && causa.Identificadores.Single() == new IdentificadorDoItem("formularios", "ISENCAO_TAXA"));
    }

    [Theory]
    [InlineData(OperacaoQueCongela.Publicar, 0, FormularioProcessoErrorCodes.PrazoMenorQueInscricao)]
    [InlineData(OperacaoQueCongela.Retificar, 0, FormularioProcessoErrorCodes.PrazoMenorQueInscricao)]
    [InlineData(OperacaoQueCongela.Publicar, 1, FormularioProcessoErrorCodes.PrazoDeEnvioComecaAntesDaFase)]
    [InlineData(OperacaoQueCongela.Publicar, 2, FormularioProcessoErrorCodes.PrazoDeEnvioTerminaDepoisDaFase)]
    [InlineData(OperacaoQueCongela.Publicar, 3, FormularioProcessoErrorCodes.PrazoDeEnvioComecaDepoisDoFim)]
    public async Task Congelar_PrazoRecusado_IdentificaFormulario(OperacaoQueCongela operacao, int defeito, string codigo)
    {
        ApoioDosIdentificadoresDoFormulario apoio = new(operacao);
        apoio.DeclararPrazo(defeito);

        Result resultado = await apoio.CongelarAsync();

        resultado.Errors.Should().Contain(causa => causa.Error.Code == codigo
            && causa.Identificadores != null && causa.Identificadores.Single() == new IdentificadorDoItem("formularios", "INSCRICAO"));
    }

    [Fact]
    public async Task Congelar_ConsequenciaNaInscricao_IdentificaFormulario()
    {
        ApoioDosIdentificadoresDoFormulario apoio = new(OperacaoQueCongela.Publicar);
        apoio.DeclararConsequenciaNaInscricao();

        Result resultado = await apoio.CongelarAsync();

        resultado.Errors.Should().Contain(causa => causa.Error.Code == FormularioProcessoErrorCodes.ConsequenciaEmFormularioDaInscricao
            && causa.Field == "/formularios/0/consequenciaDaFaltaDeEnvio" && causa.Identificadores != null
            && causa.Identificadores.Single() == new IdentificadorDoItem("formularios", "INSCRICAO"));
    }

    [Theory]
    [InlineData(ConsequenciaDoDescumprimento.RetiraOAcrescimo, "ConsequenciasDoDescumprimento.AcrescimoNaoOferecido")]
    [InlineData(ConsequenciaDoDescumprimento.RetiraAModalidade, "ConsequenciasDoDescumprimento.SemModalidadeEmQuestao")]
    public async Task Publicar_ConsequenciaNaHabilitacao_IdentificaFormulario(ConsequenciaDoDescumprimento consequencia, string codigo)
    {
        ApoioDosIdentificadoresDoFormulario apoio = new(OperacaoQueCongela.Publicar);
        apoio.DeclararConsequenciaNaHabilitacao(consequencia);
        Result resultado = await apoio.CongelarAsync();
        resultado.Errors.Should().Contain(causa => causa.Error.Code == codigo && causa.Field == "/formularios/0/consequenciaDaFaltaDeEnvio"
            && causa.Identificadores != null && causa.Identificadores.Single() == new IdentificadorDoItem("formularios", "HABILITACAO"));
    }

    [Theory]
    [InlineData(false, "ProcessoSeletivo.DadoColetadoNaoMaisDeclarado", "codigoDoDado")]
    [InlineData(true, "ItemFormulario.TipoDeCampoIncoerenteComDominio", "tipoDeCampo")]
    public async Task Publicar_CatalogoAlterado_IdentificaFormulario(bool formaIncoerente, string codigo, string campo)
    {
        ApoioDosIdentificadoresDoFormulario apoio = new(OperacaoQueCongela.Publicar);
        apoio.AlterarCatalogo(formaIncoerente);
        string ponteiro = $"/formularios/0/itens/{apoio.IndiceDoItem(DadoCitadoDeTeste.Dado)}/{campo}";

        Result resultado = await apoio.CongelarAsync();

        resultado.Errors.Should().Contain(causa => causa.Error.Code == codigo && causa.Field == ponteiro
            && causa.Identificadores != null && causa.Identificadores.Single() == new IdentificadorDoItem("formularios", "INSCRICAO"));
    }

    [Fact]
    public async Task Publicar_ConsequenciaEmFormularioFacultativo_IdentificaFormulario()
    {
        ApoioDosIdentificadoresDoFormulario apoio = new(OperacaoQueCongela.Publicar);
        apoio.DeclararConsequenciaNaIsencao();

        Result resultado = await apoio.CongelarAsync();

        resultado.Errors.Should().Contain(causa => causa.Error.Code == FormularioProcessoErrorCodes.ConsequenciaEmFormularioFacultativo
            && causa.Field == "/formularios/1/consequenciaDaFaltaDeEnvio" && causa.Identificadores != null
            && causa.Identificadores.Single() == new IdentificadorDoItem("formularios", "ISENCAO_TAXA"));
    }

    [Fact]
    public async Task Publicar_CopiaDoGrupoIncoerente_IdentificaFormulario()
    {
        ApoioDosIdentificadoresDoFormulario apoio = new(OperacaoQueCongela.Publicar);
        apoio.AlterarDominioCitadoPeloGrupo();
        Result resultado = await apoio.CongelarAsync();
        resultado.Errors.Should().Contain(causa => causa.Field == "/formularios/0/grupos/0/exibicao/0/0/valor"
            && causa.Error.Code == "PredicadoDnf.ValorForaDoDominio" && causa.Identificadores != null
            && causa.Identificadores.Single() == new IdentificadorDoItem("formularios", "INSCRICAO"));
    }
}
