namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosFormulariosComConsequencia;

public sealed class PrazosDeEnvioDosFormulariosRecusaDoEnvioTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fim = Inicio.AddDays(1);
    private static readonly TimeZoneInfo Fuso = TimeZoneInfo.CreateCustomTimeZone("teste", TimeSpan.FromHours(-3), "teste", "teste");

    [Theory]
    [InlineData(-10, true)]
    [InlineData(0, false)]
    [InlineData(864000000000, false)]
    [InlineData(864000000010, true)]
    public void RecusaDoEnvio_NasPontas_RespeitaInclusividade(long ticks, bool recusado)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        DomainError? recusa = PrazosDeEnvioDosFormularios.RecusaDoEnvio(formulario, CronogramaDoProcesso.Do(processo.CronogramaFases), Inicio.AddTicks(ticks), Fuso);
        (recusa is not null).Should().Be(recusado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RecusaDoEnvio_FaseComExtremoAusente_FechaEnvio(bool semInicio)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.CronogramaFases.Single(f => f.Id == fase).RetificarPeriodo(semInicio ? null : Inicio, semInicio ? Fim : null);
        DomainError? recusa = PrazosDeEnvioDosFormularios.RecusaDoEnvio(processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!, CronogramaDoProcesso.Do(processo.CronogramaFases), Inicio, Fuso);
        recusa!.Message.Should().Be("O prazo de envio deste formulário ainda não está definido.");
    }

    [Fact]
    public void RecusaDoEnvio_PrazoProprioEncerrado_RecusaMesmoComFaseAberta()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        formulario.DeclararPrazoDeEnvio(new JanelaDeTempo(null, Inicio.AddHours(12)));
        DomainError? recusa = PrazosDeEnvioDosFormularios.RecusaDoEnvio(formulario, CronogramaDoProcesso.Do(processo.CronogramaFases), Inicio.AddHours(13), Fuso);
        recusa!.Code.Should().Be(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
        recusa.Message.Should().Be("O envio deste formulário se encerrou em 01/02/2026 às 09h00, no horário de Belém (PA).");
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Causas_FormularioObrigatorioComPrazoMenor_Recusa(bool encurtaInicio)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, null);
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!;
        FaseCronograma fase = processo.CronogramaFases.Single(f => f.Id == formulario.FaseId);
        fase.RetificarPeriodo(Inicio, Fim);
        formulario.DeclararPrazoDeEnvio(new(encurtaInicio ? Inicio.AddHours(1) : null, encurtaInicio ? null : Fim.AddHours(-1)));
        PrazosDeEnvioDosFormularios.Causas(processo.Declaracao()).Select(c => c.Error.Code)
            .Should().Contain(FormularioProcessoErrorCodes.PrazoMenorQueInscricao);
    }

    [Fact]
    public void Causas_FormularioDeHabilitacaoComPrazoMenor_Aceita()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(Inicio.AddHours(1), Fim.AddHours(-1)));
        PrazosDeEnvioDosFormularios.Causas(processo.Declaracao()).Select(c => c.Error.Code)
            .Should().NotContain(FormularioProcessoErrorCodes.PrazoMenorQueInscricao);
    }
    [Theory]
    [InlineData(null, null, 0, 24)]
    [InlineData(2, null, 2, 24)]
    [InlineData(null, 20, 0, 20)]
    [InlineData(2, 20, 2, 20)]
    public void RecusaDoEnvio_FormasDePrazo_ResolveCadaExtremo(int? inicio, int? fim, int esperadoInicio, int esperadoFim)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        formulario.DeclararPrazoDeEnvio(new(inicio is null ? null : Inicio.AddHours(inicio.Value), fim is null ? null : Inicio.AddHours(fim.Value)));
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(processo.CronogramaFases);
        PrazosDeEnvioDosFormularios.RecusaDoEnvio(formulario, cronograma, Inicio.AddHours(esperadoInicio), Fuso).Should().BeNull();
        PrazosDeEnvioDosFormularios.RecusaDoEnvio(formulario, cronograma, Inicio.AddHours(esperadoFim).AddTicks(10), Fuso).Should().NotBeNull();
    }

    [Fact]
    public void RecusaDoEnvio_FaseSemDatas_InformaPrazoIndefinido()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.CronogramaFases.Single(f => f.Id == fase).RetificarPeriodo(null, null);
        DomainError? recusa = PrazosDeEnvioDosFormularios.RecusaDoEnvio(processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!, CronogramaDoProcesso.Do(processo.CronogramaFases), Inicio, Fuso);
        recusa!.Message.Should().Be("O prazo de envio deste formulário ainda não está definido.");
    }

    [Fact]
    public void RecusaDoEnvio_AntesDoInicio_InformaDataNoFusoInstitucional()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        DomainError? recusa = PrazosDeEnvioDosFormularios.RecusaDoEnvio(processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!, CronogramaDoProcesso.Do(processo.CronogramaFases), Inicio.AddTicks(-10), Fuso);
        recusa!.Message.Should().Be("O envio deste formulário começa em 31/01/2026 às 21h00, no horário de Belém (PA).");
    }

    [Fact]
    public void RecusaDoEnvio_FormulariosNaMesmaFase_ConsideraPrazoDeCadaUm()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        DefinirFormulario(processo, "VIZINHO", fase, false);
        FormularioProcesso primeiro = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        FormularioProcesso segundo = processo.Formularios.Single(f => f.Codigo.Valor == "VIZINHO");
        primeiro.DeclararPrazoDeEnvio(new(null, Inicio.AddHours(12)));
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(processo.CronogramaFases);
        PrazosDeEnvioDosFormularios.RecusaDoEnvio(primeiro, cronograma, Inicio.AddHours(13), Fuso).Should().NotBeNull();
        PrazosDeEnvioDosFormularios.RecusaDoEnvio(segundo, cronograma, Inicio.AddHours(13), Fuso).Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RecusaDoEnvio_ObrigatorioOuFacultativo_AplicaOMesmoPrazo(bool obrigatorio)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        DefinirFormulario(processo, "TESTE", fase, obrigatorio);
        FormularioProcesso formulario = processo.Formularios.Single(f => f.Codigo.Valor == "TESTE");
        PrazosDeEnvioDosFormularios.RecusaDoEnvio(formulario, CronogramaDoProcesso.Do(processo.CronogramaFases), Fim.AddTicks(10), Fuso).Should().NotBeNull();
    }

    private static void DefinirFormulario(ProcessoSeletivo processo, string codigo, Guid fase, bool obrigatorio)
    {
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar(codigo).Value!, fase, obrigatorio);
        processo.DefinirFormulario(declarado, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).Select(static pagina => pagina.Codigo)])).IsSuccess.Should().BeTrue();
    }

}
