namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosFormulariosComConsequencia;

public sealed class PrazoEfetivoDaConvocacaoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fim = Inicio.AddDays(5);

    private static readonly JanelaDeTempo Chamada = new(Inicio, Fim);

    [Fact(DisplayName = "Sem prazo no formulário, vale o período atual da chamada, prorrogado ou não")]
    public void Calcular_FormularioSemPrazo_HerdaOPeriodoDaChamada()
    {
        FormularioProcesso formulario = Formulario(prazo: null);

        PrazoEfetivoDaConvocacao.Calcular(formulario, Chamada, []).Should().Be(Chamada);
        PrazoEfetivoDaConvocacao.Calcular(formulario, new JanelaDeTempo(Inicio, Fim.AddDays(2)), [])
            .Fim.Should().Be(Fim.AddDays(2));
    }

    [Fact(DisplayName = "O início e o fim declarados no formulário valem no lugar dos da chamada")]
    public void Calcular_PrazoDeclarado_ValeODoFormulario()
    {
        JanelaDeTempo declarado = new(Inicio.AddDays(1), Fim.AddDays(-1));

        PrazoEfetivoDaConvocacao.Calcular(Formulario(declarado), Chamada, []).Should().Be(declarado);
    }

    [Fact(DisplayName = "Retificação publicada antes do fim adia o fim declarado, e a seguinte adia de novo")]
    public void Calcular_AdiadoAntesDoFim_ValeOUltimoFim()
    {
        FimDeclaradoDepois[] depois =
        [
            new(Inicio.AddDays(6), Inicio.AddDays(10)),
            new(Inicio.AddDays(2), Inicio.AddDays(7)),
        ];

        PrazoEfetivoDaConvocacao.Calcular(Formulario(new JanelaDeTempo(null, Fim)), Chamada, depois)
            .Should().Be(new JanelaDeTempo(Inicio, Inicio.AddDays(10)));
    }

    [Fact(DisplayName = "Retificação publicada depois do fim não reabre o envio")]
    public void Calcular_PublicadaDepoisDoFim_NaoReabre()
    {
        FimDeclaradoDepois[] depois = [new(Fim.AddSeconds(1), Fim.AddDays(3))];

        PrazoEfetivoDaConvocacao.Calcular(Formulario(new JanelaDeTempo(null, Fim)), Chamada, depois)
            .Fim.Should().Be(Fim);
    }

    [Fact(DisplayName = "Retificação que antecipa o fim não encurta o prazo de quem já foi chamado")]
    public void Calcular_FimAntecipado_MantemOPrazo()
    {
        FimDeclaradoDepois[] depois = [new(Inicio.AddDays(1), Fim.AddDays(-2))];

        PrazoEfetivoDaConvocacao.Calcular(Formulario(new JanelaDeTempo(null, Fim)), Chamada, depois)
            .Fim.Should().Be(Fim);
    }

    private static FormularioProcesso Formulario(JanelaDeTempo? prazo)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        formulario.DeclararPrazoDeEnvio(prazo);
        return formulario;
    }
}
