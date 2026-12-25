namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.RecursosParaQuemJulga;

/// <summary>O aviso único das bancas em que uma só pessoa decide o recurso, sem votação.</summary>
public sealed class AvisosDoRecursoDecididoPorUmaPessoaTests
{
    private const string Fase = "AVALIACAO";
    private const string Entrevistadora = "'Banca de entrevista 1' (etapa na posição 1)";
    private const string Dedicada = "'Banca de análise de recursos 1' (fase 'Fase de avaliação')";

    private static readonly ProcedimentoDeRecursoDeclarado[] DaNota = [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)];

    private static readonly TipoDeBancaCopiado Entrevista = Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa);

    private static RegraDeDeliberacao SemVotacao() =>
        RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!;

    private static BancaDaEtapa AvaliadoraSemVotacao() => BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value, Entrevista, SemVotacao());

    private static BancaRequerida DedicadaSemVotacao() =>
        BancaRequerida.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.DeRecursos(Guid.CreateVersion7()), [], SemVotacao());

    private static ModeloDeEtapa ComRecurso(params BancaDaEtapa[] bancas) => EtapaComRecurso("Redação", Fase, DaNota, false, bancas);

    private static ModeloDeFase FaseSemRecurso(params BancaRequerida[] bancas) => new ModeloDeFase(Fase, 1) with { Bancas = bancas };

    private static IReadOnlyList<AvisoConformidade> Avisos(ModeloDeFase fase, params ModeloDeEtapa[] etapas) =>
        AvisosDoRecursoDecididoPorUmaPessoa.Dos(Fases(fase), Etapas(etapas));

    private static IReadOnlyList<AvisoConformidade> AvisosComRecursosRecusados(ModeloDeFase fase, ModeloDeEtapa etapa) =>
        AvisosDoRecursoDecididoPorUmaPessoa.Dos(
            CronogramaDoProcesso.Do([fase.Adotada()]), EtapasDoProcesso.Das([etapa.Adotada()], ComPartesRecusadas("etapas[0].recursos")));

    private static string DeUmaBanca(string banca) =>
        $"Uma só pessoa decide, sem votação, o recurso que couber à banca {banca}. Confirme que o edital prevê essa forma.";

    private static string DeDuasBancas(string primeira, string segunda) =>
        $"Uma só pessoa decide, sem votação, cada recurso que couber às bancas {primeira} e {segunda}. Confirme que o edital prevê essa forma.";

    [Fact(DisplayName = "A avaliadora que julga o recurso sem votação é avisada, com o código e a dimensão do cronograma")]
    public void UmaAvaliadoraQueJulga_UmAviso()
    {
        AvisoConformidade aviso = Avisos(FaseSemRecurso(), ComRecurso(AvaliadoraSemVotacao())).Should().ContainSingle().Subject;

        aviso.Codigo.Should().Be(CodigosDeAvisoDeConformidade.RecursoDecididoPorUmaPessoa);
        aviso.Dimensao.Should().Be(DimensaoConformidade.Cronograma);
        aviso.Mensagem.Should().Be(DeUmaBanca(Entrevistadora));
    }

    [Fact(DisplayName = "Duas avaliadoras que julgam saem num aviso só, cada uma citada uma vez")]
    public void DuasAvaliadoras_UmAvisoComAsDuas() =>
        Avisos(FaseSemRecurso(), ComRecurso(AvaliadoraSemVotacao(), AvaliadoraSemVotacao())).Should().ContainSingle().Which.Mensagem.Should().Be(
            DeDuasBancas(Entrevistadora, "'Banca de entrevista 2' (etapa na posição 1)"));

    [Fact(DisplayName = "A avaliadora que julga por vários procedimentos é citada uma vez")]
    public void AvaliadoraComVariosProcedimentos_CitadaUmaVez()
    {
        TipoDeBancaCopiado dosDoisTipos = Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa, TipoMotivoDeDecisao.AnaliseDocumental);
        ModeloDeEtapa etapa = EtapaComRecurso(
            "Redação", Fase, [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa), Procedimento(TipoMotivoDeDecisao.AnaliseDocumental)], false,
            BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value, dosDoisTipos, SemVotacao()));

        Avisos(FaseSemRecurso(), etapa).Should().ContainSingle().Which.Mensagem.Should().Be(DeUmaBanca(Entrevistadora));
    }

    [Fact(DisplayName = "A dedicada que vota dispensa o aviso da avaliadora, e retirá-la traz o aviso")]
    public void DedicadaQueVota_DispensaOAvisoDaAvaliadora()
    {
        ModeloDeEtapa etapa = ComRecurso(AvaliadoraSemVotacao());

        Avisos(FaseSemRecurso(BancasDeTeste.DeRecursosDaFase()), etapa).Should().BeEmpty();
        Avisos(FaseSemRecurso(), etapa).Should().ContainSingle().Which.Mensagem.Should().Be(DeUmaBanca(Entrevistadora));
    }

    [Fact(DisplayName = "Com a avaliadora e a dedicada em ato individual, só a dedicada é citada")]
    public void AvaliadoraEDedicadaSemVotacao_SoADedicada() =>
        Avisos(FaseSemRecurso(DedicadaSemVotacao()), ComRecurso(AvaliadoraSemVotacao())).Should().ContainSingle().Which.Mensagem.Should().Be(DeUmaBanca(Dedicada));

    [Fact(DisplayName = "A dedicada de 1ª instância e a de 2ª instância em ato individual são avisadas")]
    public void DedicadasDasDuasInstancias_SemVotacao_Avisadas()
    {
        BancaRequerida segunda = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.DeSegundaInstancia(), [], SemVotacao());
        ModeloDeFase fase = FaseComRecurso(Fase, DaNota, true, DedicadaSemVotacao(), segunda);

        Avisos(fase).Should().ContainSingle().Which.Mensagem.Should().Be(
            DeDuasBancas(Dedicada, "'Banca de análise de recursos de 2ª instância 1' (fase 'Fase de avaliação')"));
    }

    [Fact(DisplayName = "A dedicada em ato individual é avisada mesmo sem recurso para julgar")]
    public void DedicadaSemRecurso_Avisada() =>
        Avisos(FaseSemRecurso(DedicadaSemVotacao())).Should().ContainSingle().Which.Mensagem.Should().Be(DeUmaBanca(Dedicada));

    [Fact(DisplayName = "A banca que vota e a banca sem regra de deliberação não são avisadas")]
    public void VotacaoCompletaOuSemRegra_SemAviso()
    {
        ModeloDeEtapa queVota = ComRecurso(NaEtapa(Entrevista));
        ModeloDeEtapa semRegra = ComRecurso(BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value, Entrevista, null));

        Avisos(FaseSemRecurso(), queVota).Should().BeEmpty();
        Avisos(FaseSemRecurso(), semRegra).Should().BeEmpty();
    }

    [Fact(DisplayName = "Com os recursos da etapa recusados na leitura, a avaliadora sem outro recurso não é avisada")]
    public void RecursosRecusados_SoAvaliadora_SemAviso() =>
        AvisosComRecursosRecusados(FaseSemRecurso(), ComRecurso(AvaliadoraSemVotacao())).Should().BeEmpty();

    [Fact(DisplayName = "Com os recursos da etapa recusados na leitura, a avaliadora que julga o recurso da fase é avisada")]
    public void RecursosRecusados_ComRecursoDaFase_AvaliadoraAvisada() =>
        AvisosComRecursosRecusados(FaseComRecurso(Fase, DaNota), ComRecurso(AvaliadoraSemVotacao()))
            .Should().ContainSingle().Which.Mensagem.Should().Be(DeUmaBanca(Entrevistadora));

    [Fact(DisplayName = "Com os recursos da etapa recusados na leitura, a dedicada em ato individual é avisada")]
    public void RecursosRecusados_ComDedicada_DedicadaAvisada() =>
        AvisosComRecursosRecusados(FaseSemRecurso(DedicadaSemVotacao()), ComRecurso(AvaliadoraSemVotacao()))
            .Should().ContainSingle().Which.Mensagem.Should().Be(DeUmaBanca(Dedicada));

    [Fact(DisplayName = "As bancas da fase são citadas antes das bancas da etapa")]
    public void BancasDaFaseEDaEtapa_FaseAntes()
    {
        ModeloDeEtapa semRecursoDaNota = EtapaNaFase(Fase) with { Bancas = [AvaliadoraSemVotacao()] };
        BancaRequerida segunda = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.DeSegundaInstancia(), [], SemVotacao());

        Avisos(FaseComRecurso(Fase, DaNota, false, segunda), semRecursoDaNota).Should().ContainSingle().Which.Mensagem.Should().Be(
            DeDuasBancas("'Banca de análise de recursos de 2ª instância 1' (fase 'Fase de avaliação')", Entrevistadora));
    }
}
