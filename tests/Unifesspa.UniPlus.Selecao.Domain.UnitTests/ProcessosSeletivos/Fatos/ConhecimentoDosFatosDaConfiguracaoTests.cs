namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Fatos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Fatos.ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste;

/// <summary>
/// O conhecimento dos fatos montado da configuração e do catálogo: as coletas dos formulários na ordem que a publicação
/// usa, a fase do catálogo contra a fase do ponto e as dependências dos derivados, as do catálogo e as das regras de
/// derivação do processo.
/// </summary>
public sealed class ConhecimentoDosFatosDaConfiguracaoTests
{
    private const string Derivado = "REGIME_DE_VAGA";
    private const string CalculadoNaHabilitacao = "RESULTADO_DA_CHAMADA";
    private const string DerivadoDoCatalogo = "DEPENDENCIA_DO_CATALOGO";
    private const string FatoSoDoArquivo = "DADO_SO_DO_ARQUIVO";

    private readonly ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste _cenario = Criar();

    private CatalogoDosFatosCitados Catalogo(IReadOnlyDictionary<string, IReadOnlyCollection<string>>? derivados = null) =>
        new(
            new Dictionary<string, string>
            {
                [FatoDaInscricao] = _cenario.FaseDaInscricao.Codigo,
                [CalculadoNaHabilitacao] = _cenario.FaseDaHabilitacao.Codigo,
                [Derivado] = _cenario.FaseDaInscricao.Codigo,
            },
            [FatoDaInscricao, FatoDaIsencao, FatoDaHabilitacao],
            derivados ?? new Dictionary<string, IReadOnlyCollection<string>>())
        {
            FatosDeIntegracao = ["NOTA_EXTERNA"],
        };

    private ConhecimentoDosFatos Conhecimento(CatalogoDosFatosCitados? catalogo = null) =>
        ConhecimentoDosFatos.Da(_cenario.Processo.Declaracao(), catalogo ?? Catalogo());

    private PontoDeUso Ponto(PapelDoFormularioDeTeste papel, FaseCronograma fase) =>
        Conhecimento().PontoDaExigencia(FormularioDeTeste.CodigoDoPapel(papel), fase.Id)!;

    [Fact(DisplayName = "As coletas vêm na ordem ordinal do código, mesmo com os formulários gravados em outra ordem")]
    public void Coletas_VemNaOrdemOrdinalDoCodigo()
    {
        Conhecimento().Coletas.Select(static coleta => coleta.Formulario.Codigo.Valor)
            .Should().Equal("HABILITACAO", "INSCRICAO", "ISENCAO_TAXA");
    }

    [Fact(DisplayName = "O cronograma e o catálogo são os da configuração e os informados")]
    public void CronogramaECatalogo_SaoOsDeEntrada()
    {
        CatalogoDosFatosCitados catalogo = Catalogo();

        ConhecimentoDosFatos conhecimento = Conhecimento(catalogo);

        conhecimento.Cronograma.Should().BeEquivalentTo(_cenario.Processo.CronogramaFases);
        conhecimento.Catalogo.FaseDoCatalogoPorFato.Should().BeEquivalentTo(catalogo.FaseDoCatalogoPorFato);
        conhecimento.Catalogo.FatosDeclarados.Should().BeEquivalentTo(catalogo.FatosDeclarados);
        conhecimento.Catalogo.FatosDeIntegracao.Should().Equal("NOTA_EXTERNA");
    }

    [Fact(DisplayName = "O fato do formulário da inscrição é conhecido na habilitação, e o da habilitação não é conhecido na inscrição")]
    public void FatoDeFormulario_ConhecidoSoNoPontoQueAlcancaOFormulario()
    {
        ConhecimentoDosFatos conhecimento = Conhecimento();

        conhecimento.NoPonto(FatoDaInscricao, Ponto(PapelDoFormularioDeTeste.Habilitacao, _cenario.FaseDaHabilitacao))
            .Should().Be(ConhecimentoDoFatoNoPonto.Conhecido);
        conhecimento.NoPonto(FatoDaHabilitacao, Ponto(PapelDoFormularioDeTeste.Inscricao, _cenario.FaseDaInscricao))
            .Should().Be(ConhecimentoDoFatoNoPonto.RespostaNaoAlcancada);
    }

    [Fact(DisplayName = "O fato calculado na fase da habilitação é conhecido nela e não na inscrição")]
    public void FatoCalculado_ConhecidoSoDaFaseDoCatalogoEmDiante()
    {
        ConhecimentoDosFatos conhecimento = Conhecimento();

        conhecimento.NoPonto(CalculadoNaHabilitacao, Ponto(PapelDoFormularioDeTeste.Habilitacao, _cenario.FaseDaHabilitacao))
            .Should().Be(ConhecimentoDoFatoNoPonto.Conhecido);
        conhecimento.NoPonto(CalculadoNaHabilitacao, Ponto(PapelDoFormularioDeTeste.Inscricao, _cenario.FaseDaInscricao))
            .Should().Be(ConhecimentoDoFatoNoPonto.ConhecidoEmFasePosterior);
    }

    [Fact(DisplayName = "O derivado por regra do processo depende dos fatos que a regra cita, no ponto de uso")]
    public void DerivadoPorRegra_DependeDosFatosQueARegraCita()
    {
        _cenario.Processo.DefinirRegrasDerivacao([DerivadoQueDependeDe(FatoDaHabilitacao)]).IsSuccess.Should().BeTrue();
        ConhecimentoDosFatos conhecimento = Conhecimento();

        conhecimento.NoPonto(Derivado, Ponto(PapelDoFormularioDeTeste.Inscricao, _cenario.FaseDaInscricao))
            .Should().Be(ConhecimentoDoFatoNoPonto.DependenciaDesconhecida);
        conhecimento.NoPonto(Derivado, Ponto(PapelDoFormularioDeTeste.Habilitacao, _cenario.FaseDaHabilitacao))
            .Should().Be(ConhecimentoDoFatoNoPonto.Conhecido);
    }

    [Fact(DisplayName = "As dependências do derivado no catálogo e as da regra do processo se somam, sem repetir")]
    public void DependenciasDoCatalogoEDaRegra_SeSomamSemRepetir()
    {
        _cenario.Processo.DefinirRegrasDerivacao([DerivadoQueDependeDe(FatoDaInscricao)]).IsSuccess.Should().BeTrue();
        CatalogoDosFatosCitados catalogo = Catalogo(new Dictionary<string, IReadOnlyCollection<string>>
        {
            [Derivado] = [FatoDaInscricao, FatoDaHabilitacao],
            [DerivadoDoCatalogo] = [FatoDaIsencao],
        });

        IReadOnlyDictionary<string, IReadOnlyCollection<string>> dependencias = Conhecimento(catalogo).Catalogo.DependenciasDosDerivados;

        dependencias[Derivado].Should().Equal(FatoDaInscricao, FatoDaHabilitacao);
        dependencias[DerivadoDoCatalogo].Should().Equal(FatoDaIsencao);
        catalogo.DependenciasDosDerivados[Derivado].Should().Equal(FatoDaInscricao, FatoDaHabilitacao);
    }

    [Fact(DisplayName = "Sem regra de derivação declarada, só a derivação da oferta de vagas se soma às dependências do catálogo")]
    public void SemRegraDeDerivacaoDeclarada_SoAsDaOfertaSeSomamAoCatalogo()
    {
        CatalogoDosFatosCitados catalogo = Catalogo(new Dictionary<string, IReadOnlyCollection<string>> { [DerivadoDoCatalogo] = [FatoDaIsencao] });

        Conhecimento(catalogo).Catalogo.DependenciasDosDerivados.Keys.Should().BeEquivalentTo(DerivadoDoCatalogo, "MODALIDADE");
    }

    [Fact(DisplayName = "Com a importação declarada, os relatórios considerados ficam vazios até existir o catálogo de leiautes")]
    public void ComImportacaoDeclarada_RelatoriosConsideradosVazios()
    {
        ConhecimentoDosFatos conhecimento = ConhecimentoDoProcessoImportado();

        conhecimento.Relatorios.Considerados.Should().BeEmpty();
    }

    [Fact(DisplayName = "O fato declarado que só o arquivo importado traz fica fora do processo, mesmo com a importação declarada")]
    public void FatoSoDoArquivo_ForaDoProcessoComAImportacaoDeclarada()
    {
        ConhecimentoDosFatos conhecimento = ConhecimentoDoProcessoImportado();

        conhecimento.NoPonto(FatoSoDoArquivo, PontoDoPrimeiroFormulario(conhecimento)).Should().Be(ConhecimentoDoFatoNoPonto.ForaDoProcesso);
    }

    [Fact(DisplayName = "O fato que o relatório declarado traz em toda linha é conhecido, no dia em que o catálogo de leiautes preencher os relatórios")]
    public void FatoSoDoArquivo_ConhecidoQuandoORelatorioOTrazEmTodaLinha()
    {
        ConhecimentoDosFatos conhecimento = ConhecimentoDoProcessoImportado() with
        {
            Relatorios = new([LeiauteDeTeste.Criar("RELATORIO_DE_TESTE", LeiauteDeTeste.EmTodaLinha(FatoSoDoArquivo))], []),
        };

        conhecimento.NoPonto(FatoSoDoArquivo, PontoDoPrimeiroFormulario(conhecimento)).Should().Be(ConhecimentoDoFatoNoPonto.Conhecido);
    }

    private static ConhecimentoDosFatos ConhecimentoDoProcessoImportado()
    {
        ProcessoSeletivo processo = ProcessoDaImportacaoDeTeste.ImportadoConforme();
        processo.ImportacaoDoResultado.Should().NotBeNull();
        CatalogoDosFatosCitados catalogo = new(new Dictionary<string, string>(), [FatoSoDoArquivo], new Dictionary<string, IReadOnlyCollection<string>>());

        return ConhecimentoDosFatos.Da(processo.Declaracao(), catalogo);
    }

    private static PontoDeUso PontoDoPrimeiroFormulario(ConhecimentoDosFatos conhecimento)
    {
        FormularioDeclarado formulario = conhecimento.Coletas[0].Formulario;
        return new PontoDeUso(conhecimento.Cronograma.Single(fase => fase.Id == formulario.FaseId), formulario);
    }
}
