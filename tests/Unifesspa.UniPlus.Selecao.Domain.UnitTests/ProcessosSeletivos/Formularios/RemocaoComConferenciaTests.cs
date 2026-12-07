namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class RemocaoComConferenciaTests
{
    [Fact]
    public void PlanejarRemocao_CitacoesEmDoisFormularios_AcumulaRecusasSemCampo()
    {
        FormularioProcesso origem = Formulario(PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso primeiro = Formulario(PapelDoFormularioDeTeste.Habilitacao);
        FormularioProcesso segundo = Formulario(PapelDoFormularioDeTeste.IsencaoTaxa);
        ConfiguracaoDeclarada configuracao = Configuracao([origem, primeiro, segundo],
            [Item("TEM_RENDA", 0).Em(origem), ItemQueCita("A", 0, "TEM_RENDA").Em(primeiro), ItemQueCita("B", 0, "TEM_RENDA").Em(segundo)], []);

        Result<MudancaDaConfiguracao> resultado = RegrasDosFormularios.PlanejarRemocao(configuracao, origem.Codigo, CatalogoDosDadosCitados.Vazio);

        resultado.Errors.Should().HaveCount(2).And.OnlyContain(e => e.Field == null && e.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        resultado.Errors.Select(e => e.Error.Message).Should().Contain(m => m.Contains("HABILITACAO")).And.Contain(m => m.Contains("ISENCAO"));
    }

    [Fact]
    public void PlanejarRemocao_CitacoesEmTermoESecao_AcumulaRecusas()
    {
        FormularioProcesso origem = Formulario(PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso destino = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao, PaginasComExibicao("TEM_RENDA"));
        ConfiguracaoDeclarada configuracao = Configuracao([origem, destino], [Item("TEM_RENDA", 0).Em(origem)], [TermoQueCita("TEM_RENDA").Em(destino)]);

        Result<MudancaDaConfiguracao> resultado = RegrasDosFormularios.PlanejarRemocao(configuracao, origem.Codigo, CatalogoDosDadosCitados.Vazio);

        resultado.Errors.Should().HaveCount(2).And.OnlyContain(e => e.Field == null && e.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        resultado.Errors.Select(e => e.Error.Message).Should().Contain(m => m.Contains("RENDA")).And.Contain(m => m.Contains("TERMO_0"));
    }

    [Fact]
    public void PlanejarRemocao_SemCitacaoPrejudicadaEAoRestarFormularioSemFase_Aceita()
    {
        FormularioProcesso origem = Formulario(PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso destino = Formulario(PapelDoFormularioDeTeste.Habilitacao);
        ConfiguracaoDeclarada configuracao = Configuracao([origem, destino], [ItemQueCita("A", 0, "CALCULADO").Em(destino)], []);
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitados.Vazio with { DadosCalculados = ["CALCULADO"], FaseDoCatalogoPorDado = new Dictionary<string, string> { ["CALCULADO"] = "HABILITACAO" } };

        Result<MudancaDaConfiguracao> resultado = RegrasDosFormularios.PlanejarRemocao(configuracao, origem.Codigo, catalogo);

        resultado.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void PlanejarRemocao_ExigenciaECitacaoIndependentes_AcumulaRecusas()
    {
        FormularioProcesso origem = Formulario(PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso destino = Formulario(PapelDoFormularioDeTeste.Habilitacao);
        ConfiguracaoDeclarada anterior = Configuracao([origem, destino], [Item("TEM_RENDA", 0).Em(origem), ItemQueCita("A", 0, "TEM_RENDA").Em(destino)], []);
        DocumentoExigido documento = ApoioDosDocumentosExigidosDoProcessoSeletivo.Exigencia(Guid.Parse("b623c376-816e-4c6f-8b0e-e69d8315cb39"));
        ConfiguracaoDeclarada configuracao = new(anterior.Identidade, anterior.Cronograma, anterior.Avaliacao, anterior.Vagas, new([documento], []), anterior.Coleta, anterior.DivulgacaoETaxa);

        Result<MudancaDaConfiguracao> resultado = RegrasDosFormularios.PlanejarRemocao(configuracao, origem.Codigo, CatalogoDosDadosCitados.Vazio);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(FormulariosDeclaradosErrorCodes.RemocaoDeFormularioComExigencia, GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        resultado.Errors[1].Field.Should().BeNull();
    }

    [Fact]
    public void PlanejarRemocao_OrigemDeDadoCalculado_RecusaCitacaoEmOutroFormulario()
    {
        FormularioProcesso origem = Formulario(PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso destino = Formulario(PapelDoFormularioDeTeste.Habilitacao);
        ConfiguracaoDeclarada configuracao = Configuracao([origem, destino], [DataDeNascimento(Obrigatoriedade.Sempre).Em(origem), CitaFaixaEtaria(0).Em(destino)], []);

        Result<MudancaDaConfiguracao> resultado = RegrasDosFormularios.PlanejarRemocao(configuracao, origem.Codigo, FormularioDeTeste.CatalogoDeTeste);

        resultado.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(e => e.Field == null && e.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido && e.Error.Message.Contains("FAIXA_ETARIA"));
    }

    private static FormularioProcesso Formulario(PapelDoFormularioDeTeste papel) => LigacaoAoFormulario.FormularioNoPapel(papel);

    private static ConfiguracaoDeclarada Configuracao(FormularioProcesso[] formularios, DadoColetado[] itens, TermoExigidoFormulario[] termos)
    {
        ConfiguracaoDeclarada baseDoTeste = ConfiguracaoDeclaradaDeTeste.Vazia();
        ColetaDeclarada coleta = new(itens, [], formularios, termos, [], [], null);
        return new(baseDoTeste.Identidade, baseDoTeste.Cronograma, baseDoTeste.Avaliacao, baseDoTeste.Vagas, baseDoTeste.Exigencias, coleta, baseDoTeste.DivulgacaoETaxa);
    }
}
