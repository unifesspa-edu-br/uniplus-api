namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.ApoioDosVinculosDePreAnalise;

/// <summary>A etapa de conferência confere tudo o que os formulários da produtora pedem; as demais, o que a versão liga a elas.</summary>
public sealed class ExigenciasDaEtapaDeConferenciaTests
{
    private const string DaHabilitacao = "FORM_HABILITACAO";
    private const string DoRecurso = "FORM_RECURSO";

    private readonly EtapaProcesso _preAnalise;
    private readonly EtapaProcesso _analise = Analise("analise", 2, "pre_analise");
    private readonly DocumentoExigido _semEtapa;
    private readonly DocumentoExigido _daAnalise;
    private readonly DocumentoExigido _doRecurso;
    private readonly ConfiguracaoPublicada _configuracao;

    public ExigenciasDaEtapaDeConferenciaTests()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        _preAnalise = Conferencia("pre_analise", 1, new(processo.CronogramaFases.Single().Chave.Valor, null, null));
        _analise.DefinirProdutos([ProdutoDaEtapa.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Preliminar)]).IsSuccess.Should().BeTrue();
        _analise.DefinirRecursos([RecursoComOFormulario(DoRecurso, _analise.Produtos.Single().Id)]).IsSuccess.Should().BeTrue();
        processo.DefinirEtapas([_preAnalise, _analise, Etapa("base_da_nota", CaraterEtapa.Classificatoria, 99)], new([])).IsSuccess.Should().BeTrue();
        DefinirFormulario(processo, DaHabilitacao, null);
        DefinirFormulario(processo, DoRecurso, null);

        _semEtapa = Exigir(DaHabilitacao, null);
        _daAnalise = Exigir(DaHabilitacao, _analise.Id);
        _doRecurso = Exigir(DoRecurso, _analise.Id);
        _configuracao = ConfiguracaoPublicadaDeTeste.ComExigencias(ConfiguracaoPublicadaDeTeste.DoProcesso(processo),
            [.. new[] { _semEtapa, _daAnalise, _doRecurso }.Select(static documento => Regra(documento))]);
    }

    [Fact(DisplayName = "A conferência analisa o que os formulários da produtora pedem, com ou sem etapa na exigência, menos o do recurso")]
    public void ExigenciasDaEtapa_DeConferencia_SaoAsDosFormulariosDaProdutora() =>
        DadosQueAEtapaAnalisa.ExigenciasDaEtapa(_configuracao, _preAnalise.Id).Should().BeEquivalentTo([_semEtapa.Id, _daAnalise.Id]);

    [Fact(DisplayName = "A etapa sem produtora analisa só as exigências ligadas a ela")]
    public void ExigenciasDaEtapa_SemProdutora_SaoAsLigadasAEla() =>
        DadosQueAEtapaAnalisa.ExigenciasDaEtapa(_configuracao, _analise.Id).Should().BeEquivalentTo([_daAnalise.Id, _doRecurso.Id]);

    [Fact(DisplayName = "A pré-análise mostra o dado que explica por que o documento foi pedido, ainda que ele seja mais protegido que o documento, menos o de familiar")]
    public void Apurar_DeConferencia_MostraODadoQueExplicaODocumento()
    {
        DocumentoExigido contracheque = Condicionada("CATEGORIA_RENDA", "ASSALARIADO");
        DocumentoExigido autodeclaracao = Condicionada("COR_RACA", "PARDA");
        ConfiguracaoPublicada configuracao = ConfiguracaoPublicadaDeTeste.ComExigencias(_configuracao,
            [Regra(autodeclaracao), RegraDeComprovacao.CriarRegraDeDocumento(contracheque, 1, grupoDoFormularioParaRepeticao: "FAMILIA").Value!]);
        DadosQueAEtapaAnalisa daPreAnalise = new(null, ExigenciasDaBanca.SoDaEtapa(configuracao, _preAnalise.Id), configuracao,
            new Dictionary<string, ClassificacaoDeProtecao>(), FasePosteriorDeTeste.Nenhuma(configuracao));
        OcorrenciaDoGrupo membro = new("MAE", new Dictionary<string, DadoResolvido> { ["CATEGORIA_RENDA"] = Resolvido("ASSALARIADO") });

        DadosAnalisados analisados = daPreAnalise.SemApresentarDocumento(ComCorOuRacaEFamilia(membro));

        analisados.DoCandidato.Should().BeEquivalentTo(["COR_RACA"]);
        analisados.PorOcorrencia.Should().BeEmpty();
    }

    private static AvaliacaoFormulario ComCorOuRacaEFamilia(OcorrenciaDoGrupo membro) => new(
        new Dictionary<string, DadoResolvido> { ["COR_RACA"] = Resolvido("PARDA") }, [], [],
        [new("FAMILIA", "PAGINA", Ternario.Verdadeiro, Ternario.Falso, EstadoDado.Resolvido, ContagemValida: true, OcorrenciaDoCandidatoValida: true,
            [new(membro.OcorrenciaId, [], membro.Atributos, EstadoDado.Resolvido)])], []);

    private static DadoResolvido Resolvido(string valor) => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(valor));

    private static DocumentoExigido Condicionada(string dado, string valor) => DocumentoExigidoDeTeste.Novo()
        .NoFormulario(CodigoDoFormulario.Criar(DaHabilitacao).Value!).ComProtecao(ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Publico))
        .Condicional([CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!]).Criar().Value!;

    private static DocumentoExigido Exigir(string formulario, Guid? etapaId) =>
        DocumentoExigidoDeTeste.Novo().NaEtapa(etapaId).NoFormulario(CodigoDoFormulario.Criar(formulario).Value!).Criar().Value!;

    private static RegraDeComprovacao Regra(DocumentoExigido documento) =>
        RegraDeComprovacao.CriarRegraDeDocumento(documento, 0, grupoDoFormularioParaRepeticao: null).Value!;

    private static RecursoDaEtapa RecursoComOFormulario(string formulario, Guid produtoAncoraId) => RecursoDaEtapa.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64)),
        ParametrosDoRecursoDeTeste.Declarados() with { FormularioCodigo = formulario },
        produtoAncoraId).Value!;
}
