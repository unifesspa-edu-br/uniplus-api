namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.ApoioDosVinculosDePreAnalise;

/// <summary>Só a banca da análise documental abre, além do que decide, os outros documentos da habilitação, com ou sem pré-análise.</summary>
public sealed class ExigenciasDaBancaTests
{
    private const string DaHabilitacao = "FORM_HABILITACAO";
    private const string DoRecurso = "FORM_RECURSO";
    private const string DaInscricao = "FORM_INSCRICAO";

    private readonly EtapaProcesso _preAnalise = Conferencia("pre_analise", 1, new("fase", null, null));
    private readonly EtapaProcesso _analise = ComBanca(Analise("analise", 2, "pre_analise"), TipoDeBanca.AnaliseDocumental);
    private readonly EtapaProcesso _heteroidentificacao = ComBanca(Analise("heteroidentificacao", 3, "pre_analise"), TipoDeBanca.Heteroidentificacao);
    private readonly EtapaProcesso _biopsicossocial = ComBanca(Analise("biopsicossocial", 4, "pre_analise"), TipoDeBanca.AvaliacaoBiopsicossocial);
    private readonly EtapaProcesso _analiseSemPreAnalise = ComBanca(Analise("analise_sem_pre_analise", 5, null), TipoDeBanca.AnaliseDocumental);
    private readonly DocumentoExigido _renda;
    private readonly DocumentoExigido _foto;
    private readonly DocumentoExigido _laudo;
    private readonly DocumentoExigido _exame;
    private readonly DocumentoExigido _historico;
    private readonly DocumentoExigido _semEtapa;
    private readonly DocumentoExigido _doRecurso;
    private readonly DocumentoExigido _daInscricao;
    private readonly DocumentoExigido _daProdutoraEmOutraFase;
    private readonly ConfiguracaoPublicada _configuracao;

    public ExigenciasDaBancaTests()
    {
        ProcessoSeletivo processo = Processo();
        Guid habilitacao = processo.CronogramaFases.Single().Id;
        _renda = Exigir(habilitacao, _analise, DaHabilitacao);
        _foto = Exigir(habilitacao, _heteroidentificacao, DaHabilitacao);
        _laudo = Exigir(habilitacao, _biopsicossocial, DaHabilitacao);
        _exame = Exigir(habilitacao, _biopsicossocial, DaHabilitacao);
        _historico = Exigir(habilitacao, _analiseSemPreAnalise, DaHabilitacao);
        _semEtapa = Exigir(habilitacao, null, DaHabilitacao);
        _doRecurso = Exigir(habilitacao, null, DoRecurso);
        _daInscricao = Exigir(Guid.CreateVersion7(), null, DaInscricao);
        _daProdutoraEmOutraFase = Exigir(Guid.CreateVersion7(), null, DaHabilitacao);
        _configuracao = ConfiguracaoPublicadaDeTeste.ComExigencias(ConfiguracaoPublicadaDeTeste.DoProcesso(processo),
            [.. new[] { _renda, _foto, _laudo, _exame, _historico, _semEtapa, _doRecurso, _daInscricao, _daProdutoraEmOutraFase }.Select(static documento =>
                RegraDeComprovacao.CriarRegraDeDocumento(documento, 0, grupoDoFormularioParaRepeticao: null).Value!)]);
    }

    [Fact(DisplayName = "A análise ligada à pré-análise decide as da etapa e só confere fotos, laudos, exames e o documento sem etapa, menos o do formulário de recurso")]
    public void De_AnaliseLigadaAPreAnalise_SoConfereAsQueNaoSaoDaEtapa()
    {
        ExigenciasDaBanca daBanca = De(_analise);

        daBanca.DaEtapa.Should().BeEquivalentTo([_renda.Id]);
        daBanca.SoParaConferir.Should().BeEquivalentTo([_foto.Id, _laudo.Id, _exame.Id, _historico.Id, _semEtapa.Id, _daProdutoraEmOutraFase.Id]);
        daBanca.Abre(_renda.Id).Should().BeTrue();
        daBanca.Abre(_laudo.Id).Should().BeTrue();
        daBanca.Abre(_doRecurso.Id).Should().BeFalse();
        daBanca.MostraCpfEFamilia.Should().BeTrue();
    }

    [Fact(DisplayName = "A heteroidentificação e a biopsicossocial ligadas à pré-análise abrem só as próprias exigências")]
    public void De_OutrasBancasLigadasAPreAnalise_AbremSoAsProprias()
    {
        ConferirSoAsProprias(De(_heteroidentificacao), _foto);
        ConferirSoAsProprias(De(_biopsicossocial), _laudo, _exame);
        De(_heteroidentificacao).Abre(_laudo.Id).Should().BeFalse();
        De(_biopsicossocial).Abre(_renda.Id).Should().BeFalse();
    }

    [Fact(DisplayName = "A análise sem pré-análise decide as da etapa e confere os outros documentos da habilitação, menos o do recurso e o de outra fase")]
    public void De_AnaliseSemPreAnalise_ConfereOsOutrosDaHabilitacao()
    {
        ExigenciasDaBanca daBanca = De(_analiseSemPreAnalise);

        daBanca.DaEtapa.Should().BeEquivalentTo([_historico.Id]);
        daBanca.SoParaConferir.Should().BeEquivalentTo([_renda.Id, _foto.Id, _laudo.Id, _exame.Id, _semEtapa.Id]);
        daBanca.Abre(_doRecurso.Id).Should().BeFalse();
        daBanca.Abre(_daInscricao.Id).Should().BeFalse();
    }

    [Fact(DisplayName = "A banca da pré-análise abre só o que os formulários da produtora dela pedem, e vê o CPF e a família")]
    public void De_BancaDaPreAnalise_AbreSoAsDaProdutora()
    {
        ExigenciasDaBanca daBanca = De(_preAnalise);

        daBanca.MostraCpfEFamilia.Should().BeTrue();
        daBanca.SoParaConferir.Should().BeEmpty();
        daBanca.Abre(_laudo.Id).Should().BeTrue();
        daBanca.Abre(_daInscricao.Id).Should().BeFalse();
        daBanca.Abre(_doRecurso.Id).Should().BeFalse();
    }

    private static void ConferirSoAsProprias(ExigenciasDaBanca daBanca, params DocumentoExigido[] proprias)
    {
        daBanca.DaEtapa.Should().BeEquivalentTo(proprias.Select(static documento => documento.Id));
        daBanca.SoParaConferir.Should().BeEmpty();
        daBanca.MostraCpfEFamilia.Should().BeFalse();
    }

    private ExigenciasDaBanca De(EtapaProcesso etapa) => ExigenciasDaBanca.De(_configuracao, etapa.Bancas.Single());

    private ProcessoSeletivo Processo()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        _preAnalise.DefinirBancas([BancasDaChamadaDeTeste.Banca("banca_pre_analise", TipoDeBanca.AnaliseDocumental, PapelDaBanca.ConfereEPedeReenvio)]);
        _analise.DefinirProdutos([ProdutoDaEtapa.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Preliminar)]).IsSuccess.Should().BeTrue();
        _analise.DefinirRecursos([RecursoComOFormulario(DoRecurso, _analise.Produtos.Single().Id)]).IsSuccess.Should().BeTrue();
        processo.DefinirEtapas([_preAnalise, _analise, _heteroidentificacao, _biopsicossocial, _analiseSemPreAnalise,
            Etapa("base_da_nota", CaraterEtapa.Classificatoria, 99)], new([])).IsSuccess.Should().BeTrue();
        DefinirFormulario(processo, DaHabilitacao, null);
        DefinirFormulario(processo, DoRecurso, null);
        return processo;
    }

    private static EtapaProcesso ComBanca(EtapaProcesso etapa, TipoDeBanca tipo)
    {
        etapa.DefinirBancas([BancasDaChamadaDeTeste.Banca($"banca_{etapa.Chave.Valor}", tipo)]);
        return etapa;
    }

    private static DocumentoExigido Exigir(Guid faseId, EtapaProcesso? etapa, string formulario) =>
        DocumentoExigidoDeTeste.Novo().NaFase(faseId).NaEtapa(etapa?.Id).NoFormulario(CodigoDoFormulario.Criar(formulario).Value!).Criar().Value!;

    private static RecursoDaEtapa RecursoComOFormulario(string formulario, Guid produtoId) => RecursoDaEtapa.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64)),
        ParametrosDoRecursoDeTeste.Declarados() with { FormularioCodigo = formulario }, produtoId).Value!;
}
