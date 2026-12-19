namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste;

/// <summary>
/// O conhecimento dos dados montado da configuração e do catálogo: as coletas dos formulários na ordem que a publicação
/// usa, a fase do catálogo contra a fase do ponto e as dependências dos derivados, as do catálogo e as das regras de
/// derivação do processo.
/// </summary>
public sealed class ConhecimentoDosDadosDaConfiguracaoTests
{
    private const string Derivado = "REGIME_DE_VAGA";
    private const string CalculadoNaHabilitacao = "RESULTADO_DA_CHAMADA";
    private const string DerivadoDoCatalogo = "DEPENDENCIA_DO_CATALOGO";
    private const string DadoSoDoArquivo = "DADO_SO_DO_ARQUIVO";

    private readonly ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste _cenario = Criar();

    private CatalogoDosDadosCitados Catalogo(IReadOnlyDictionary<string, IReadOnlyCollection<string>>? derivados = null) =>
        new(
            new Dictionary<string, string>
            {
                [DadoDaInscricao] = _cenario.FaseDaInscricao.Codigo,
                [CalculadoNaHabilitacao] = _cenario.FaseDaHabilitacao.Codigo,
                [Derivado] = _cenario.FaseDaInscricao.Codigo,
            },
            [DadoDaInscricao, DadoDaIsencao, DadoDaHabilitacao],
            derivados ?? new Dictionary<string, IReadOnlyCollection<string>>())
        {
            DadosDeIntegracao = ["NOTA_EXTERNA"],
        };

    private ConhecimentoDosDados Conhecimento(CatalogoDosDadosCitados? catalogo = null) =>
        ConhecimentoDosDados.Da(_cenario.Processo.Declaracao(), catalogo ?? Catalogo());

    private PontoDeUso Ponto(PapelDoFormularioDeTeste papel, FaseCronograma fase) =>
        Conhecimento().PontoDaExigencia(FormularioDeTeste.CodigoDoPapel(papel), fase.Id)!;

    [Fact(DisplayName = "As coletas vêm na ordem ordinal do código, mesmo com os formulários gravados em outra ordem")]
    public void Coletas_VemNaOrdemOrdinalDoCodigo()
    {
        Conhecimento().Coletas.Select(static coleta => coleta.Formulario.Codigo.Valor)
            .Should().Equal("HABILITACAO", "INSCRICAO", "ISENCAO_TAXA", "RECURSO_RESULTADO");
    }

    [Fact(DisplayName = "O cronograma e o catálogo são os da configuração e os informados")]
    public void CronogramaECatalogo_SaoOsDeEntrada()
    {
        CatalogoDosDadosCitados catalogo = Catalogo();

        ConhecimentoDosDados conhecimento = Conhecimento(catalogo);

        conhecimento.Cronograma.Should().BeEquivalentTo(_cenario.Processo.CronogramaFases);
        conhecimento.Catalogo.FaseDoCatalogoPorDado.Should().BeEquivalentTo(catalogo.FaseDoCatalogoPorDado);
        conhecimento.Catalogo.DadosDeclarados.Should().BeEquivalentTo(catalogo.DadosDeclarados);
        conhecimento.Catalogo.DadosDeIntegracao.Should().Equal("NOTA_EXTERNA");
    }

    [Fact(DisplayName = "O dado do formulário da inscrição é conhecido na habilitação, e o da habilitação não é conhecido na inscrição")]
    public void DadoDeFormulario_ConhecidoSoNoPontoQueAlcancaOFormulario()
    {
        ConhecimentoDosDados conhecimento = Conhecimento();

        conhecimento.NoPonto(DadoDaInscricao, Ponto(PapelDoFormularioDeTeste.Habilitacao, _cenario.FaseDaHabilitacao))
            .Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
        conhecimento.NoPonto(DadoDaHabilitacao, Ponto(PapelDoFormularioDeTeste.Inscricao, _cenario.FaseDaInscricao))
            .Should().Be(ConhecimentoDoDadoNoPonto.RespostaNaoAlcancada);
    }

    [Fact(DisplayName = "O dado calculado na fase da habilitação é conhecido nela e não na inscrição")]
    public void DadoCalculado_ConhecidoSoDaFaseDoCatalogoEmDiante()
    {
        ConhecimentoDosDados conhecimento = Conhecimento();

        conhecimento.NoPonto(CalculadoNaHabilitacao, Ponto(PapelDoFormularioDeTeste.Habilitacao, _cenario.FaseDaHabilitacao))
            .Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
        conhecimento.NoPonto(CalculadoNaHabilitacao, Ponto(PapelDoFormularioDeTeste.Inscricao, _cenario.FaseDaInscricao))
            .Should().Be(ConhecimentoDoDadoNoPonto.ConhecidoEmFasePosterior);
    }

    [Fact(DisplayName = "O derivado por regra do processo depende dos dados que a regra cita, no ponto de uso")]
    public void DerivadoPorRegra_DependeDosDadosQueARegraCita()
    {
        _cenario.Processo.DefinirRegrasDerivacao([DerivadoQueDependeDe(DadoDaHabilitacao)]).IsSuccess.Should().BeTrue();
        ConhecimentoDosDados conhecimento = Conhecimento();

        conhecimento.NoPonto(Derivado, Ponto(PapelDoFormularioDeTeste.Inscricao, _cenario.FaseDaInscricao))
            .Should().Be(ConhecimentoDoDadoNoPonto.DependenciaDesconhecida);
        conhecimento.NoPonto(Derivado, Ponto(PapelDoFormularioDeTeste.Habilitacao, _cenario.FaseDaHabilitacao))
            .Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }

    [Fact(DisplayName = "As dependências do derivado no catálogo e as da regra do processo se somam, sem repetir")]
    public void DependenciasDoCatalogoEDaRegra_SeSomamSemRepetir()
    {
        _cenario.Processo.DefinirRegrasDerivacao([DerivadoQueDependeDe(DadoDaInscricao)]).IsSuccess.Should().BeTrue();
        CatalogoDosDadosCitados catalogo = Catalogo(new Dictionary<string, IReadOnlyCollection<string>>
        {
            [Derivado] = [DadoDaInscricao, DadoDaHabilitacao],
            [DerivadoDoCatalogo] = [DadoDaIsencao],
        });

        IReadOnlyDictionary<string, IReadOnlyCollection<string>> dependencias = Conhecimento(catalogo).Catalogo.DependenciasDosDerivados;

        dependencias[Derivado].Should().Equal(DadoDaInscricao, DadoDaHabilitacao);
        dependencias[DerivadoDoCatalogo].Should().Equal(DadoDaIsencao);
        catalogo.DependenciasDosDerivados[Derivado].Should().Equal(DadoDaInscricao, DadoDaHabilitacao);
    }

    [Fact(DisplayName = "Sem regra de derivação declarada, só a derivação da oferta de vagas se soma às dependências do catálogo")]
    public void SemRegraDeDerivacaoDeclarada_SoAsDaOfertaSeSomamAoCatalogo()
    {
        CatalogoDosDadosCitados catalogo = Catalogo(new Dictionary<string, IReadOnlyCollection<string>> { [DerivadoDoCatalogo] = [DadoDaIsencao] });

        Conhecimento(catalogo).Catalogo.DependenciasDosDerivados.Keys.Should().BeEquivalentTo(DerivadoDoCatalogo, "MODALIDADE");
    }

    [Fact(DisplayName = "Com a importação declarada, os relatórios considerados ficam vazios até existir o catálogo de leiautes")]
    public void ComImportacaoDeclarada_RelatoriosConsideradosVazios()
    {
        ConhecimentoDosDados conhecimento = ConhecimentoDoProcessoImportado();

        conhecimento.Relatorios.Considerados.Should().BeEmpty();
    }

    [Fact(DisplayName = "O dado declarado que só o arquivo importado traz fica fora do processo, mesmo com a importação declarada")]
    public void DadoSoDoArquivo_ForaDoProcessoComAImportacaoDeclarada()
    {
        ConhecimentoDosDados conhecimento = ConhecimentoDoProcessoImportado();

        conhecimento.NoPonto(DadoSoDoArquivo, PontoDoPrimeiroFormulario(conhecimento)).Should().Be(ConhecimentoDoDadoNoPonto.ForaDoProcesso);
    }

    [Fact(DisplayName = "O dado que o relatório declarado traz em toda linha é conhecido, no dia em que o catálogo de leiautes preencher os relatórios")]
    public void DadoSoDoArquivo_ConhecidoQuandoORelatorioOTrazEmTodaLinha()
    {
        ConhecimentoDosDados conhecimento = ConhecimentoDoProcessoImportado() with
        {
            Relatorios = new([LeiauteDeTeste.Criar("RELATORIO_DE_TESTE", LeiauteDeTeste.EmTodaLinha(DadoSoDoArquivo))], []),
        };

        conhecimento.NoPonto(DadoSoDoArquivo, PontoDoPrimeiroFormulario(conhecimento)).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }

    private static ConhecimentoDosDados ConhecimentoDoProcessoImportado()
    {
        ProcessoSeletivo processo = ProcessoDaImportacaoDeTeste.ImportadoConforme();
        processo.ImportacaoDoResultado.Should().NotBeNull();
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string>(), [DadoSoDoArquivo], new Dictionary<string, IReadOnlyCollection<string>>());

        return ConhecimentoDosDados.Da(processo.Declaracao(), catalogo);
    }

    private static PontoDeUso PontoDoPrimeiroFormulario(ConhecimentoDosDados conhecimento)
    {
        FormularioDeclarado formulario = conhecimento.Coletas[0].Formulario;
        return new PontoDeUso(conhecimento.Cronograma.Single(fase => fase.Id == formulario.FaseId), formulario);
    }
}
