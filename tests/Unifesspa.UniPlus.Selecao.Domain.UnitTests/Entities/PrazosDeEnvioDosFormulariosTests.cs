namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosFormulariosComConsequencia;

public sealed class PrazosDeEnvioDosFormulariosTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fim = new(2026, 2, 2, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Causas_FaseRetificadaEPrazoDeclaradoMantido_RecusaNosCamposDoDocumento(int cenario)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid faseId = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, faseId);
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        JanelaDeTempo prazo = PrazoPublicado(cenario);
        formulario.DeclararPrazoDeEnvio(prazo);
        PrazosDeEnvioDosFormularios.Causas(processo.Declaracao()).Should().BeEmpty();
        RetificarFase(processo, faseId, cenario);
        formulario.PrazoDeEnvio.Should().Be(prazo);
        ConferirCausasDaFaseRetificada(processo, formulario, cenario);
    }

    private static JanelaDeTempo PrazoPublicado(int cenario) => cenario switch
    {
        0 => new(Inicio, Inicio.AddHours(12)),
        1 => new(null, Inicio.AddHours(12)),
        _ => new(Inicio.AddHours(12), null),
    };

    private static void RetificarFase(ProcessoSeletivo processo, Guid faseId, int cenario)
    {
        (DateTimeOffset inicio, DateTimeOffset fim) = cenario switch
        {
            0 => (Inicio.AddHours(1), Inicio.AddHours(11)),
            1 => (Inicio.AddHours(13), Fim),
            _ => (Inicio, Inicio.AddHours(11)),
        };
        processo.CronogramaFases.Single(f => f.Id == faseId).RetificarPeriodo(inicio, fim);
    }

    private static void ConferirCausasDaFaseRetificada(ProcessoSeletivo processo, FormularioProcesso formulario, int cenario)
    {
        FormularioProcesso inscricao = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!;
        OrigemNoDocumento origem = OrigemNoDocumento.DaLista("formularios", [(inscricao.Codigo.Valor, 0), (formulario.Codigo.Valor, 1)],
            static itens => itens.OrderBy(static codigo => codigo, StringComparer.Ordinal), []);
        FieldError[] causas = PonteiroNoDocumento.Converter(PrazosDeEnvioDosFormularios.Causas(processo.Declaracao().ComOrigemDoDocumento(origem)), origem).ToArray();
        causas.Select(c => c.Error.Code).Should().Equal(CodigosDaFaseRetificada(cenario));
        causas.Select(c => c.Field).Should().Equal(CamposDaFaseRetificada(cenario));
    }

    private static string[] CodigosDaFaseRetificada(int cenario) => cenario == 0
            ? [FormularioProcessoErrorCodes.PrazoDeEnvioComecaAntesDaFase, FormularioProcessoErrorCodes.PrazoDeEnvioTerminaDepoisDaFase]
            : [FormularioProcessoErrorCodes.PrazoDeEnvioComecaDepoisDoFim];

    private static string[] CamposDaFaseRetificada(int cenario) => cenario switch
    {
        0 => ["/formularios/1/inicioDoEnvio", "/formularios/1/fimDoEnvio"],
        1 => ["/formularios/1/fimDoEnvio"],
        _ => ["/formularios/1/inicioDoEnvio"],
    };

    [Theory]
    [InlineData(-1, 3, FormularioProcessoErrorCodes.PrazoDeEnvioComecaAntesDaFase, FormularioProcessoErrorCodes.PrazoDeEnvioTerminaDepoisDaFase)]
    [InlineData(-1, -2, FormularioProcessoErrorCodes.PrazoDeEnvioComecaAntesDaFase, FormularioProcessoErrorCodes.PrazoDeEnvioComecaDepoisDoFim)]
    public void Causas_DuasCausas_RespeitaOrdem(int inicio, int fim, string primeira, string segunda)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(Inicio.AddDays(inicio), Inicio.AddDays(fim)));
        PrazosDeEnvioDosFormularios.Causas(processo.Declaracao()).Select(c => c.Error.Code).Should().Equal(primeira, segunda);
    }

    [Fact]
    public void PrazoDeEnvioResolvido_ExtremosAusentes_HerdaDaFase()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        formulario.DeclararPrazoDeEnvio(new(null, Fim));
        formulario.PrazoDeEnvioResolvido(new(Inicio, Fim.AddDays(1))).Should().Be(new JanelaDeTempo(Inicio, Fim));
        formulario.DeclararPrazoDeEnvio(new(null, null));
        formulario.PrazoDeEnvio.Should().BeNull();
    }
    [Theory]
    [InlineData(null, null, 0, 1)]
    [InlineData(0, null, 0, 1)]
    [InlineData(null, 0, 0, 0)]
    [InlineData(1, 1, 1, 1)]
    public void PrazoDeEnvioResolvido_ExtremosDeclarados_CombinaComFase(int? inicio, int? fim, int esperadoInicio, int esperadoFim)
    {
        FormularioProcesso formulario = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null).FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        formulario.DeclararPrazoDeEnvio(new(inicio is null ? null : Inicio.AddDays(inicio.Value), fim is null ? null : Inicio.AddDays(fim.Value)));
        formulario.PrazoDeEnvioResolvido(new(Inicio, Fim)).Should().Be(new JanelaDeTempo(Inicio.AddDays(esperadoInicio), Inicio.AddDays(esperadoFim)));
    }

    [Theory]
    [InlineData(-1, 1, FormularioProcessoErrorCodes.PrazoDeEnvioComecaAntesDaFase)]
    [InlineData(0, 2, FormularioProcessoErrorCodes.PrazoDeEnvioTerminaDepoisDaFase)]
    [InlineData(1, 0, FormularioProcessoErrorCodes.PrazoDeEnvioComecaDepoisDoFim)]
    public void Causas_UmaCausa_IdentificaRecusa(int inicio, int fim, string codigo)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(Inicio.AddDays(inicio), Inicio.AddDays(fim)));
        PrazosDeEnvioDosFormularios.Causas(processo.Declaracao()).Select(c => c.Error.Code).Should().Equal(codigo);
    }

    [Fact]
    public void Causas_ExtremosIguaisAosDaFase_Aceita()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(Inicio.ToOffset(TimeSpan.FromHours(-3)), Fim));
        PrazosDeEnvioDosFormularios.Causas(processo.Declaracao()).Should().BeEmpty();
    }

    [Fact]
    public void Causas_SemFase_NaoJulgaEPainelFicaPendente()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(Inicio.AddDays(-1), Fim.AddDays(1)));
        PrazosDeEnvioDosFormularios.Causas(processo.Declaracao()).Should().BeEmpty();
        ItensDosFormularios.Avaliar(processo.Declaracao()).Single(i => i.Codigo == "formulario_prazo_de_envio_fora_da_fase").Ok.Should().BeFalse();
    }

    [Fact]
    public void Painel_PrazoForaDaFase_FicaPendente()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(Inicio.AddDays(-1), Fim));
        ItensDosFormularios.Avaliar(processo.Declaracao()).Single(i => i.Codigo == "formulario_prazo_de_envio_fora_da_fase").Ok.Should().BeFalse();
    }

    [Fact]
    public void DefinirFormulario_SubstituiPrazo_CopiaADeclaracao()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        JanelaDeTempo prazo = new(Inicio, Fim);
        processo.DefinirFormulario(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Habilitacao, null), null, FormularioDeTeste.Paginas(), null, new(null, prazo), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas()).Select(static pagina => pagina.Codigo)])).IsSuccess.Should().BeTrue();
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.PrazoDeEnvio.Should().Be(prazo);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Causas_FaseSemUmExtremo_ConfereSomenteOLimiteExistente(bool semInicio)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.CronogramaFases.Single(f => f.Id == fase).RetificarPeriodo(semInicio ? null : Inicio, semInicio ? Fim : null);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(Inicio.AddDays(-1), Fim.AddDays(1)));
        PrazosDeEnvioDosFormularios.Causas(processo.Declaracao()).Select(c => c.Error.Code).Should().Equal(semInicio
            ? FormularioProcessoErrorCodes.PrazoDeEnvioTerminaDepoisDaFase : FormularioProcessoErrorCodes.PrazoDeEnvioComecaAntesDaFase);
    }

    [Fact]
    public void Causas_FaseInvertida_NaoJulgaPrazo()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.CronogramaFases.Single(f => f.Id == fase).RetificarPeriodo(Fim, Inicio);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(Inicio.AddDays(-1), Fim.AddDays(1)));
        PrazosDeEnvioDosFormularios.Causas(processo.Declaracao()).Should().BeEmpty();
    }

    [Fact]
    public void Causas_InstanteComFusoEFraçãoSubmicrossegundo_AceitaLimite()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(Inicio.ToOffset(TimeSpan.FromHours(-3)).AddTicks(1), Fim));
        PrazosDeEnvioDosFormularios.Causas(processo.Declaracao()).Should().BeEmpty();
    }

    [Fact]
    public void Causas_DoisFormulariosNaOrdemDeOrigem_RespeitaPosicoesEnviadas()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        FormularioProcesso inscricao = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!;
        FormularioProcesso habilitacao = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        inscricao.DeclararPrazoDeEnvio(new(Inicio.AddYears(-10), null));
        habilitacao.DeclararPrazoDeEnvio(new(Inicio.AddDays(-1), null));
        OrigemNoDocumento origem = OrigemNoDocumento.DaLista("formularios", [(inscricao.Codigo.Valor, 0), (habilitacao.Codigo.Valor, 1)],
            static itens => itens.OrderBy(static codigo => codigo, StringComparer.Ordinal), []);
        FieldError[] causas = PrazosDeEnvioDosFormularios.Causas(processo.Declaracao().ComOrigemDoDocumento(origem)).ToArray();
        causas.Select(c => c.Error.Message).Should().SatisfyRespectively(m => m.Should().Contain(inscricao.Codigo.Valor), m => m.Should().Contain(habilitacao.Codigo.Valor));
        PonteiroNoDocumento.Converter(causas, origem).Select(c => c.Field).Should().Equal("/formularios/0/inicioDoEnvio", "/formularios/1/inicioDoEnvio");
    }

    [Fact]
    public void Causas_FaseForaDoCronograma_NaoJulgaPrazo()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(Inicio.AddDays(-1), Fim.AddDays(1)));
        ConfiguracaoDeclarada original = processo.Declaracao();
        CronogramaDeclarado cronograma = new(original.Cronograma.Localidade, original.Cronograma.AlgoritmoContagemPrazo, [.. original.Cronograma.CronogramaFases.Where(f => f.Id != fase)]);
        ConfiguracaoDeclarada semFase = new(original.Identidade, cronograma, original.Avaliacao, original.Vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
        PrazosDeEnvioDosFormularios.Causas(semFase).Should().BeEmpty();
        ItensDosFormularios.Avaliar(semFase).Single(i => i.Codigo == "formulario_prazo_de_envio_fora_da_fase").Ok.Should().BeFalse();
    }

    [Fact]
    public void Conferencia_FasePrazoEIsencao_RespeitaOrdemDasCausas()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(Inicio.AddDays(-1), null));
        processo.DefinirFormulario(PapelDoFormularioDeTeste.IsencaoTaxa, null, null, FormularioDeTeste.Paginas(), null, null).IsSuccess.Should().BeTrue();
        processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(true, 100m, ["CADASTRO_UNICO"]).Value!).IsSuccess.Should().BeTrue();
        string[] codigos = [.. CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), CadastrosDeTeste.Para(processo)).Select(c => c.Error.Code)];
        codigos.Should().Contain(FormularioProcessoErrorCodes.SemFase);
        Array.IndexOf(codigos, FormularioProcessoErrorCodes.SemFase).Should().BeLessThan(Array.IndexOf(codigos, FormularioProcessoErrorCodes.PrazoDeEnvioComecaAntesDaFase));
        Array.IndexOf(codigos, FormularioProcessoErrorCodes.TaxaSemFormularioDeIsencao).Should().BeGreaterThan(Array.IndexOf(codigos, FormularioProcessoErrorCodes.PrazoDeEnvioComecaAntesDaFase));
    }

}
