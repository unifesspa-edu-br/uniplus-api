namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConsequenciasDoDescumprimento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaCoerenciaDaConsequencia;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosFormulariosComConsequencia;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;

/// <summary>
/// A consequência da falta de envio declarada no formulário: o pedido de isenção e o formulário que coleta a inscrição
/// só admitem a consequência sem efeito no resultado, e nos demais ela é conferida como a das exigências.
/// </summary>
public sealed class ConsequenciasDosFormulariosTests
{
    [Fact]
    public void Facultativos_SemEfeito_NaoRecusa()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.IsencaoTaxa, ConsequenciaDoDescumprimento.SemEfeitoNoResultado);
        ConsequenciasDosFormularios.Facultativos(processo.Declaracao()).Should().BeEmpty();
    }

    [Fact]
    public void DaInscricao_SemEfeito_NaoRecusa()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, ConsequenciaDoDescumprimento.SemEfeitoNoResultado);
        ConsequenciasDosFormularios.DaInscricao(processo.Declaracao(), Cronograma(processo.Declaracao())).Should().BeEmpty();
    }

    [Fact]
    public void Facultativos_PedidoDeIsencaoComConsequencia_RecusaNoCampoDoFormulario()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.IsencaoTaxa, ConsequenciaDoDescumprimento.EliminaDoProcesso);

        FieldError recusa = ConsequenciasDosFormularios.Facultativos(processo.Declaracao()).Should().ContainSingle().Subject;

        recusa.Error.Code.Should().Be(FormularioProcessoErrorCodes.ConsequenciaEmFormularioFacultativo);
        recusa.Field.Should().Be("formularios[1].consequenciaDaFaltaDeEnvio");
        recusa.Error.Message.Should().Be("O formulário 'ISENCAO_TAXA' é facultativo, e a consequência declarada para a falta de envio dele muda o resultado. Declare «Sem efeito no resultado» ou retire a consequência.");
    }

    [Fact]
    public void DaInscricao_FormularioDeInscricaoComConsequencia_RecusaNoCampoDoFormulario()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, ConsequenciaDoDescumprimento.EliminaDoProcesso);

        FieldError recusa = ConsequenciasDosFormularios.DaInscricao(processo.Declaracao(), Cronograma(processo.Declaracao())).Should().ContainSingle().Subject;

        recusa.Error.Code.Should().Be(FormularioProcessoErrorCodes.ConsequenciaEmFormularioDaInscricao);
        recusa.Field.Should().Be("formularios[0].consequenciaDaFaltaDeEnvio");
        recusa.Error.Message.Should().Be("O formulário 'INSCRICAO' coleta a inscrição, e a consequência declarada para a falta de envio dele muda o resultado. Declare «Sem efeito no resultado» ou retire a consequência.");
    }

    [Fact]
    public void DaInscricao_FormularioDeHabilitacaoNaFaseQueColetaInscricao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo, coletaInscricao: true);
        processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, fase, null, FormularioDeTeste.Paginas(), null, ConsequenciaDoDescumprimento.EliminaDoProcesso)
            .IsSuccess.Should().BeTrue();

        FieldError recusa = ConsequenciasDosFormularios.DaInscricao(processo.Declaracao(), Cronograma(processo.Declaracao())).Should().ContainSingle().Subject;

        recusa.Error.Code.Should().Be(FormularioProcessoErrorCodes.ConsequenciaEmFormularioDaInscricao);
        recusa.Field.Should().Be("formularios[0].consequenciaDaFaltaDeEnvio");
    }

    [Fact]
    public void Causas_FormularioDeHabilitacaoQueEliminaDoProcesso_NaoRecusa()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.EliminaDoProcesso);

        Causas(processo.Declaracao(), processo).Should().BeEmpty();
    }

    [Fact]
    public void Causas_FormularioSemConsequencia_NaoRecusaNemNoPedidoDeIsencao()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.IsencaoTaxa, null);

        Causas(processo.Declaracao(), processo).Should().BeEmpty();
    }

    [Fact]
    public void Facultativos_PedidoDeIsencaoRecusadoNaoGeraAsCausasDeCoerencia()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.IsencaoTaxa, ConsequenciaDoDescumprimento.RetiraAModalidade);

        Causas(processo.Declaracao(), processo).Select(static c => c.Error.Code)
            .Should().Equal(FormularioProcessoErrorCodes.ConsequenciaEmFormularioFacultativo);
    }

    [Fact]
    public void Acrescimo_FormularioObrigatorioSemFatorOferecido_Recusa()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.RetiraOAcrescimo);

        ConsequenciasDosFormularios.Acrescimo(processo.Declaracao(), Cronograma(processo.Declaracao())).Should().ContainSingle()
            .Which.Field.Should().Be("formularios[0].consequenciaDaFaltaDeEnvio");
    }

    [Fact]
    public void Acrescimo_FormularioObrigatorioComFatorOferecido_Aceita()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.RetiraOAcrescimo);
        ConfiguracaoDoFada fada = ConfiguracaoDoFada.Criar(
            ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), "v1", HashFixo), 1.2m, null,
            FormularioDeTeste.DadoBooleanoDaInscricao, new BaseLegalCongelada(Guid.CreateVersion7(), "PORTARIA", "PORTARIA", "Portaria", "Inclusão regional", [("1504208", "Marabá", "PA")])).Value!;
        processo.DefinirFada(true, fada).IsSuccess.Should().BeTrue();

        ConsequenciasDosFormularios.Acrescimo(processo.Declaracao(), Cronograma(processo.Declaracao())).Should().BeEmpty();
    }

    [Fact]
    public void SemModalidade_RetiraAModalidadeSemExigenciaNoFormulario_Recusa()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.RetiraAModalidade);

        ConsequenciasDosFormularios.SemModalidade(processo.Declaracao(), Dados(processo), Cronograma(processo.Declaracao())).Should().ContainSingle()
            .Which.Field.Should().Be("formularios[0].consequenciaDaFaltaDeEnvio");
    }

    [Theory]
    [InlineData("LB_PPI", false)]
    [InlineData("INEXISTENTE", true)]
    public void SemModalidade_ExigenciaDoFormulario_ConfereAModalidadeAlcancada(string codigo, bool recusa)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.RetiraAModalidade);
        ExigirNoFormulario(processo, PapelDoFormularioDeTeste.Habilitacao, codigo);

        ConsequenciasDosFormularios.SemModalidade(processo.Declaracao(), Dados(processo), Cronograma(processo.Declaracao())).Any().Should().Be(recusa);
    }

    [Fact]
    public void SemModalidade_ExigenciaGeralNoFormulario_AlcancaTodasAsModalidadesERecusa()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.RetiraAModalidade);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        DocumentoExigido geral = DocumentoGeral(fase, obrigatorio: false, consequencia: null, papel: PapelDoFormularioDeTeste.Habilitacao);
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(geral, 0).Value!]).IsSuccess.Should().BeTrue();

        ConsequenciasDosFormularios.SemModalidade(processo.Declaracao(), Dados(processo), Cronograma(processo.Declaracao())).Should().ContainSingle()
            .Which.Field.Should().Be("formularios[0].consequenciaDaFaltaDeEnvio");
    }

    [Fact]
    public void SemModalidade_ExigenciaDeOutroFormulario_NaoConta()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.RetiraAModalidade);
        ExigirNoFormulario(processo, PapelDoFormularioDeTeste.Inscricao, "LB_PPI");

        ConsequenciasDosFormularios.SemModalidade(processo.Declaracao(), Dados(processo), Cronograma(processo.Declaracao())).Should().ContainSingle();
    }

    [Theory]
    [InlineData("LB_PPI", true)]
    [InlineData("INEXISTENTE", false)]
    public void SemAmpla_OfertaSemAmpla_RecusaQuandoAExigenciaDoFormularioAlcancaAOferta(string codigo, bool recusa)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.RetiraAModalidade);
        ConsequenciasDaRetiradaDaModalidadeTests.RetirarAmplaDaOferta(processo);
        ExigirNoFormulario(processo, PapelDoFormularioDeTeste.Habilitacao, codigo);

        ConsequenciasDosFormularios.SemAmpla(processo.Declaracao(), Dados(processo), Cronograma(processo.Declaracao())).Any().Should().Be(recusa);
    }

    [Fact]
    public void SemAmpla_OfertaComAmpla_NaoRecusa()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.RetiraAModalidade);
        ExigirNoFormulario(processo, PapelDoFormularioDeTeste.Habilitacao, "LB_PPI");

        ConsequenciasDosFormularios.SemAmpla(processo.Declaracao(), Dados(processo), Cronograma(processo.Declaracao())).Should().BeEmpty();
    }

    [Fact]
    public void Causas_FormulariosDaMesmaFase_TemConsequenciasIndependentes()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.RetiraAModalidade);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        FormularioDeclarado complementar = new(CodigoDoFormulario.Criar("HABILITACAO_COMPLEMENTAR").Value!, fase, Obrigatorio: true);
        processo.DefinirFormulario(complementar, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), null, new(ConsequenciaDoDescumprimento.EliminaDoProcesso, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).Select(static pagina => pagina.Codigo)]))
            .IsSuccess.Should().BeTrue();

        Causas(processo.Declaracao(), processo).Select(static c => (c.Field, c.Error.Code)).Should().Equal(
            ("formularios[0].consequenciaDaFaltaDeEnvio", "ConsequenciasDoDescumprimento.SemModalidadeEmQuestao"));
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.ConsequenciaDaFaltaDeEnvio.Should().Be(ConsequenciaDoDescumprimento.RetiraAModalidade);
        processo.FormularioDe(complementar.Codigo)!.ConsequenciaDaFaltaDeEnvio.Should().Be(ConsequenciaDoDescumprimento.EliminaDoProcesso);
    }

    [Fact]
    public void Causas_UmFormularioIncoerenteNaoRecusaOOutro()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.RetiraAModalidade);
        processo.DefinirFormulario(PapelDoFormularioDeTeste.IsencaoTaxa, null, null, FormularioDeTeste.Paginas(), null, ConsequenciaDoDescumprimento.EliminaDoProcesso)
            .IsSuccess.Should().BeTrue();

        Causas(processo.Declaracao(), processo).Select(static c => (c.Field, c.Error.Code)).Should().Equal(
            ("formularios[2].consequenciaDaFaltaDeEnvio", FormularioProcessoErrorCodes.ConsequenciaEmFormularioFacultativo),
            ("formularios[0].consequenciaDaFaltaDeEnvio", "ConsequenciasDoDescumprimento.SemModalidadeEmQuestao"));
    }

    [Fact]
    public void Causas_VariasRecusas_SeguemAOrdemFacultativoInscricaoEDepoisCoerencia()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.RetiraOAcrescimo);
        processo.DefinirFormulario(PapelDoFormularioDeTeste.IsencaoTaxa, null, null, FormularioDeTeste.Paginas(), null, ConsequenciaDoDescumprimento.EliminaDoProcesso)
            .IsSuccess.Should().BeTrue();
        FormularioProcesso inscricao = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!;
        processo.DefinirFormulario(PapelDoFormularioDeTeste.Inscricao, inscricao.FaseId, inscricao.Titulo, FormularioDeTeste.Paginas(), null, ConsequenciaDoDescumprimento.EliminaDoProcesso)
            .IsSuccess.Should().BeTrue();

        Causas(processo.Declaracao(), processo).Select(static c => c.Field).Should().Equal(
            "formularios[2].consequenciaDaFaltaDeEnvio",
            "formularios[1].consequenciaDaFaltaDeEnvio",
            "formularios[0].consequenciaDaFaltaDeEnvio");
    }

    [Fact]
    public void Painel_FormularioConforme_AprovaOsCincoItensDoFormulario()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.EliminaDoProcesso);

        ItensDoFormulario(processo.Declaracao(), processo).Should().HaveCount(5).And.OnlyContain(static item => item.Ok);
    }

    [Theory]
    [InlineData(PapelDoFormularioDeTeste.IsencaoTaxa, "formulario_consequencia_em_formulario_facultativo")]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, "formulario_consequencia_em_formulario_da_inscricao")]
    public void Painel_FormularioQueNaoDeclara_PendeOItemDele(PapelDoFormularioDeTeste papel, string item)
    {
        ProcessoSeletivo processo = ProcessoCom(papel, ConsequenciaDoDescumprimento.EliminaDoProcesso);

        ItensDoFormulario(processo.Declaracao(), processo).Single(i => i.Codigo == item).Ok.Should().BeFalse();
        ItensDoFormulario(processo.Declaracao(), processo).Count(static i => !i.Ok).Should().Be(1);
    }

    [Theory]
    [InlineData(ConsequenciaDoDescumprimento.RetiraOAcrescimo, "formulario_acrescimo_nao_oferecido")]
    [InlineData(ConsequenciaDoDescumprimento.RetiraAModalidade, "formulario_sem_modalidade_em_questao")]
    public void Painel_FormularioComConsequenciaIncoerente_PendeOItemDele(ConsequenciaDoDescumprimento consequencia, string item)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, consequencia);

        ItensDoFormulario(processo.Declaracao(), processo).Single(i => i.Codigo == item).Ok.Should().BeFalse();
    }

    [Fact]
    public void Painel_FormulariosRecusados_MantemTodosOsItensPendentes()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.EliminaDoProcesso);
        ConfiguracaoDeclarada configuracao = Lida([.. processo.CronogramaFases], [.. processo.Etapas], ComPartesRecusadas("formularios"), processo.Declaracao());

        ItensDoFormulario(configuracao, processo).Should().OnlyContain(static item => !item.Ok);
    }
}
