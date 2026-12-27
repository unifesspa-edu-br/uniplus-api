namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class AplicacaoDeModeloComDadoCalculadoTests
{
    private const string Modalidade = "MODALIDADE_CONVOCACAO";
    private const string Mensagem = "A regra cita dado que só é conhecido depois dela: numa fase posterior ou mais adiante no formulário.";

    [Fact]
    public void Aplicar_HabilitacaoAposResultadoFinal_AceitaECopiaTermo()
    {
        ProcessoSeletivo processo = Processo(comResultado: true);
        Result resultado = processo.AplicarModeloDeFormulario(Copia(PapelDoFormularioDeTeste.Habilitacao));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.TermosExigidos.Should().ContainSingle(t => t.TermoCodigo == "TERMO_DE_TESTE");
    }

    [Fact]
    public void Aplicar_InscricaoAntesDoResultadoFinal_RecusaComMensagemDaPublicacao()
    {
        ProcessoSeletivo processo = Processo(comResultado: true);
        Result resultado = processo.AplicarModeloDeFormulario(Copia(PapelDoFormularioDeTeste.Inscricao));
        FieldError recusa = resultado.Errors.Should().ContainSingle(e => e.Error.Code == GrafoFormularioErrorCodes.CitaDadoPosterior).Which;
        recusa.Error.Message.Should().StartWith(Mensagem).And.Contain("Formulário: INSCRICAO; regra:");
        recusa.Field.Should().BeNull();
        recusa.Origem.Should().Be(Modalidade);
    }

    [Fact]
    public void Aplicar_ResultadoFinalForaDoCronograma_Aceita()
    {
        ProcessoSeletivo processo = Processo(comResultado: false);
        processo.AplicarModeloDeFormulario(Copia(PapelDoFormularioDeTeste.Habilitacao)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Aplicar_FormularioSemFase_Aceita()
    {
        ProcessoSeletivo processo = Processo(comResultado: true);
        processo.DefinirFormulario(PapelDoFormularioDeTeste.IsencaoTaxa, null, null, FormularioDeTeste.Paginas()).IsSuccess.Should().BeTrue();
        processo.AplicarModeloDeFormulario(Copia(PapelDoFormularioDeTeste.IsencaoTaxa)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Aplicar_DependenteDeDadoDoResultadoFinalNaInscricao_RecusaComoDadoPosterior()
    {
        ProcessoSeletivo processo = Processo(comResultado: true);
        CopiaDeModeloDeFormulario copia = Copia(PapelDoFormularioDeTeste.Inscricao, "REGIME_DE_VAGA") with
        {
            DerivacoesNovas = [DerivadoQueDependeDe(Modalidade)],
        };
        Result resultado = processo.AplicarModeloDeFormulario(copia);
        resultado.Errors.Should().Contain(e => e.Error.Code == GrafoFormularioErrorCodes.CitaDadoPosterior && e.Field == null);
    }

    [Fact]
    public void Conferir_CopiaValida_NaoAlteraOProcesso()
    {
        ProcessoSeletivo processo = Processo(comResultado: true);
        DadoColetado[] itens = processo.DadosColetados.ToArray();
        ConfiguracaoDerivacaoDado[] derivacoes = processo.Declaracao().DerivacoesEfetivas().ToArray();
        FormularioProcesso[] formularios = processo.Formularios.ToArray();
        ConferirCitacoes(processo.Declaracao(), Copia(PapelDoFormularioDeTeste.Habilitacao), new HashSet<string>());
        processo.DadosColetados.Should().Equal(itens);
        processo.Declaracao().DerivacoesEfetivas().Should().Equal(derivacoes);
        processo.Formularios.Should().Equal(formularios);
    }

    [Fact]
    public void Conferir_DadoJaRecusado_MantemRecusaDeDadoPosterior()
    {
        ProcessoSeletivo processo = Processo(comResultado: true);
        IReadOnlyList<FieldError> recusas = ConferirCitacoes(processo.Declaracao(), Copia(PapelDoFormularioDeTeste.Inscricao),
            new HashSet<string> { Modalidade }).Citacoes;
        recusas.Select(static e => (e.Error.Code, e.Field)).Should().Equal(("GrafoFormulario.CitaDadoPosterior", null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_ModalidadeDiretaOuIndireta_ConcordaComOAgregado(bool indireta)
    {
        ProcessoSeletivo processo = Processo(comResultado: true);
        CopiaDeModeloDeFormulario copia = indireta ? Copia(PapelDoFormularioDeTeste.Inscricao, "REGIME_DE_VAGA") with
        { DerivacoesNovas = [DerivadoQueDependeDe(Modalidade)] } : Copia(PapelDoFormularioDeTeste.Inscricao);
        RecusasDaCopiaDoModelo antecipadas = ConferirCitacoes(processo.Declaracao(), copia, new HashSet<string> { Modalidade });
        Result agregado = processo.AplicarModeloDeFormulario(copia);
        antecipadas.Erros.Concat(antecipadas.Citacoes).Select(static e => (e.Error.Code, e.Field)).Should()
            .Equal(agregado.Errors.Select(static e => (e.Error.Code, e.Field)));
        antecipadas.Citacoes.Select(static e => (e.Error.Code, e.Field)).Should().Equal((GrafoFormularioErrorCodes.CitaDadoPosterior, null));
    }

    [Fact]
    public void Conferir_FormularioAusente_NaoRecusa()
    {
        ProcessoSeletivo processo = Processo(comResultado: true);
        IReadOnlyList<FieldError> recusas = ConferirCitacoes(processo.Declaracao(), Copia(PapelDoFormularioDeTeste.IsencaoTaxa),
            new HashSet<string>()).Citacoes;
        recusas.Should().BeEmpty();
    }

    private static RecusasDaCopiaDoModelo ConferirCitacoes(ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, IReadOnlySet<string> recusados) =>
        ConferenciaDasCitacoesDaCopiaDoModelo.Conferir(configuracao, copia,
            ColetaEnviada.DosAceitos(copia.Conteudo.Itens, copia.Conteudo.Grupos, PosicoesEnviadas.Nenhuma), recusados, [.. copia.Conteudo.Paginas.Select(PaginaEnviada.Montada)]);

    private static ProcessoSeletivo Processo(bool comResultado)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "PS Modelo", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());
        FaseCronograma inscricao = FormularioDeTeste.FaseDeInscricao(1);
        FaseCronograma resultado = FaseResultado();
        FaseCronograma habilitacao = FaseOrganizadaEmChamadasDeTeste.Criar(3, "HABILITACAO", "chamadas");
        processo.DefinirCronogramaFases(comResultado ? [inscricao, resultado, habilitacao] : [inscricao, habilitacao], [], new([])).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Inscricao);
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        return processo;
    }

    private static FaseCronograma FaseResultado() => FaseCronograma.Criar(ChaveLocal.Criar("resultado").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NaExecucao, false, false, false, false),
        new DecisoesDeCronogramaDaFase(2, null, null, UnidadesDeTeste.Ceps), new PublicacoesDaFase([], null), []).Value!;

    private static CopiaDeModeloDeFormulario Copia(PapelDoFormularioDeTeste papel, string citado = Modalidade) =>
        new(FormularioDeTeste.CodigoDoPapel(papel), new("Formulário", FormularioDeTeste.Paginas(papel), [], [], [TermoQueCita(citado)]), [],
            new ModeloDeOrigem(Guid.CreateVersion7(), "MODELO", "Modelo"))
        {
            CatalogoDosDados = new(new Dictionary<string, string> { [Modalidade] = "RESULTADO_FINAL", ["REGIME_DE_VAGA"] = "INSCRICAO" }, [],
                new Dictionary<string, IReadOnlyCollection<string>>())
            { DadosCalculados = [Modalidade, "REGIME_DE_VAGA"] },
        };
}
