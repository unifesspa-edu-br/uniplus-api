namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosFormulariosComConsequencia;

public sealed class ConferenciaDosPrazosEmEncerramentoTests
{
    private static readonly DateTimeOffset Fim = new(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo Fuso = TimeZoneInfo.CreateCustomTimeZone("teste", TimeSpan.FromHours(-3), "teste", "teste");

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Conferir_FimProprioAlterado_RecusaComCampoEMensagem(int dias)
    {
        ProcessoSeletivo processo = ProcessoComPrazo(Fim.AddDays(dias), true);
        FieldError recusa = ConferenciaDosPrazosEmEncerramento.Conferir(processo.Formularios, processo.CronogramaFases, Dados(processo, Fim, Fim.AddDays(1))).Should().ContainSingle().Subject;
        recusa.Field.Should().Be("formularios[0].fimDoEnvio");
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.PrazoVencidoAindaEmEncerramento);
        recusa.Error.Message.Should().Be("O prazo de envio do formulário 'HABILITACAO' terminou em 01/02/2026 às 09h00, no horário de Belém (PA), e ainda está sendo encerrado nas inscrições, o que o sistema faz sozinho. Envie a retificação de novo depois que o encerramento terminar.");
    }

    [Fact]
    public void Conferir_FimDaFaseAlterado_ApontaCampoDaFase()
    {
        ProcessoSeletivo processo = ProcessoComPrazo(Fim.AddDays(1), false);
        ConferenciaDosPrazosEmEncerramento.Conferir(processo.Formularios, processo.CronogramaFases, Dados(processo, Fim, Fim.AddDays(1)))
            .Should().ContainSingle().Subject.Field.Should().Be("fases[1].fim");
    }

    [Fact]
    public void Conferir_FimIgualAoPendente_NaoRecusa()
    {
        ProcessoSeletivo processo = ProcessoComPrazo(Fim, true);
        ConferenciaDosPrazosEmEncerramento.Conferir(processo.Formularios, processo.CronogramaFases, Dados(processo, Fim, Fim.AddDays(1))).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FimAlteradoSemPendencia_NaoRecusa()
    {
        ProcessoSeletivo processo = ProcessoComPrazo(Fim.AddDays(1), true);
        DadosDaExecucao semPendencia = Dados(processo, Fim, Fim.AddDays(1)) with { PrazosVencidosAEncerrar = new Dictionary<CodigoDoFormulario, DateTimeOffset>() };
        ConferenciaDosPrazosEmEncerramento.Conferir(processo.Formularios, processo.CronogramaFases, semPendencia).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FimIgualAoInstante_NaoRecusa()
    {
        ProcessoSeletivo processo = ProcessoComPrazo(Fim.AddDays(1), true);
        ConferenciaDosPrazosEmEncerramento.Conferir(processo.Formularios, processo.CronogramaFases, Dados(processo, Fim, Fim)).Should().BeEmpty();
    }

    private static ProcessoSeletivo ProcessoComPrazo(DateTimeOffset fim, bool prazoProprio)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.CronogramaFases.Single(f => f.Id == fase).RetificarPeriodo(Fim.AddDays(-10), fim);
        if (prazoProprio)
            processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new JanelaDeTempo(null, fim));
        return processo;
    }

    private static DadosDaExecucao Dados(ProcessoSeletivo processo, DateTimeOffset fim, DateTimeOffset instante) => new()
    {
        Instante = instante,
        FusoInstitucional = Fuso,
        FasesIniciadas = FasesIniciadas.Nenhuma,
        ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>(),
        PrazosVencidosAEncerrar = new Dictionary<CodigoDoFormulario, DateTimeOffset> { [processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.Codigo] = fim },
    };
}
