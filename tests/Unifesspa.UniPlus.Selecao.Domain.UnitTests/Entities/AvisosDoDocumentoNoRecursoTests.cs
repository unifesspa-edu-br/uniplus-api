namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConsequenciasDoDescumprimento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosAvisosDasExigencias;

public sealed class AvisosDoDocumentoNoRecursoTests
{
    private const string Aviso =
        "O documento \"Laudo médico\" está marcado como obrigatório no formulário de recurso. A pessoa candidata poderá recorrer sem ele.";

    private static readonly FaseCronograma FaseComRecurso = ProcessoConformeFactory.FaseConforme(
        HomologacaoDasInscricoesDeTeste.RegraDeRecurso(ProcessoConformeFactory.ProdutoPreliminarId, formularioCodigo: "HABILITACAO"));

    [Fact(DisplayName = "Documento obrigatório no formulário do recurso da fase é avisado")]
    public void Avisos_ObrigatorioNoFormularioDoRecursoDeFase_Avisa()
    {
        DocumentoExigido documento = Documento(PapelDoFormularioDeTeste.Habilitacao);

        Mensagens(Configuracao([FaseComRecurso], [documento], [Regra(documento)])).Should().Equal(Aviso);
    }

    [Fact(DisplayName = "Dois recursos no mesmo formulário geram um aviso só")]
    public void Avisos_DoisRecursosNoMesmoFormulario_AvisaUmaVez()
    {
        DocumentoExigido documento = Documento(PapelDoFormularioDeTeste.Habilitacao);

        Mensagens(Configuracao([FaseComRecurso], [documento], [Regra(documento)], [EtapaComRecurso()])).Should().Equal(Aviso);
    }

    [Fact(DisplayName = "Documento obrigatório no formulário do recurso da etapa é avisado")]
    public void Avisos_ObrigatorioNoFormularioDoRecursoDeEtapa_Avisa()
    {
        DocumentoExigido documento = Documento(PapelDoFormularioDeTeste.Habilitacao);

        Mensagens(Configuracao([], [documento], [Regra(documento)], [EtapaComRecurso()])).Should().Equal(Aviso);
    }

    [Theory(DisplayName = "Fora do formulário de recurso, ou facultativo, não há aviso")]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, true)]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao, false)]
    public void Avisos_ForaDoRecursoOuFacultativo_NaoAvisa(PapelDoFormularioDeTeste papel, bool obrigatorio)
    {
        DocumentoExigido documento = Documento(papel, obrigatorio);

        Mensagens(Configuracao([FaseComRecurso], [documento], [Regra(documento)])).Should().BeEmpty();
    }

    [Fact(DisplayName = "Do documento do recurso não se cobra a consequência")]
    public void Avisos_DocumentoDoRecursoSemConsequencia_NaoCobraAConsequencia()
    {
        DocumentoExigido documento = Documento(PapelDoFormularioDeTeste.Habilitacao);
        ConfiguracaoDeclarada configuracao = Configuracao([FaseComRecurso], [documento], [Regra(documento)]);

        // A fase vazia põe o documento depois da inscrição, onde a falta de consequência seria cobrada.
        AvisosDaFaltaDeConsequencia.Da(configuracao, CronogramaDoProcesso.Do([])).Should().BeEmpty();
    }

    [Fact(DisplayName = "Do grupo só de documentos do recurso não se cobra a consequência")]
    public void Avisos_GrupoSoDeDocumentosDoRecurso_NaoCobraAConsequencia()
    {
        DocumentoExigido primeiro = Documento(PapelDoFormularioDeTeste.Habilitacao);
        DocumentoExigido segundo = Documento(PapelDoFormularioDeTeste.Habilitacao);
        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], [Regra(primeiro), Regra(segundo)]).Value!;
        ConfiguracaoDeclarada configuracao = Configuracao([FaseComRecurso], [primeiro, segundo], [grupo, .. grupo.Itens]);

        AvisosDaFaltaDeConsequencia.Da(configuracao, CronogramaDoProcesso.Do([])).Should().BeEmpty();
    }

    private static string[] Mensagens(ConfiguracaoDeclarada configuracao) =>
        [.. AvisosDoDocumentoNoRecurso.Da(configuracao).Select(static aviso => aviso.Mensagem)];

    private static DocumentoExigido Documento(PapelDoFormularioDeTeste papel, bool obrigatorio = true) =>
        new DocumentoExigidoBuilder()
            .ComMomento(new MomentoDaExigencia(FaseComRecurso.Id, null, FormularioDeTeste.CodigoDoPapel(papel)))
            .ComIndeferimento(new IndeferimentoDoDocumento(obrigatorio, null, []))
            .Construir();

    private static RegraDeComprovacao Regra(DocumentoExigido documento) =>
        RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!;

    private static EtapaProcesso EtapaComRecurso()
    {
        EtapaProcesso etapa = ProcessoConformeFactory.Criar(declararConvencao: false).Etapas.Single();
        etapa.DefinirProdutos(
        [
            ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar),
            ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Definitivo),
        ]).IsSuccess.Should().BeTrue();
        etapa.DefinirRecursos([RecursoDaEtapa.Criar(
            ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('d', 64)),
            ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis) with { FormularioCodigo = "HABILITACAO" },
            etapa.Produtos.Single(static produto => produto.Papel == PapelDaPublicacaoPrevista.Preliminar).Id).Value!]).IsSuccess.Should().BeTrue();
        return etapa;
    }
}
